using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Penloop.Domain.Entities;
using Penloop.Domain.Enums;
using Penloop.Domain.Rules;
using Penloop.Infrastructure.Persistence;

namespace Penloop.Infrastructure.Services;

/// <summary>Takes one scan from the queue, runs it and saves its findings.</summary>
public sealed class ScanProcessor(
    PenloopDbContext db, IScanEngine engine, ScanQueue queue, TimeProvider clock, ILogger<ScanProcessor> logger)
{
    private static readonly TimeSpan MaxDuration = TimeSpan.FromMinutes(20);

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>Queues every repeating scan whose time has come.</summary>
    public async Task QueueDueScansAsync(CancellationToken ct)
    {
        var now = Now;
        var due = await db.Websites.AsNoTracking().Include(w => w.Scope).Where(w => w.NextScanAt <= now).OrderBy(w => w.NextScanAt).Take(50).ToListAsync(ct);

        foreach (var website in due)
        {
            var planned = website.NextScanAt;
            website.Repeat(website.ScanCadence, now);

            // Only one server moves the date forward, and that one queues the scan.
            var moved = await db.Websites.Where(w => w.Id == website.Id && w.NextScanAt == planned)
                .ExecuteUpdateAsync(s => s.SetProperty(w => w.NextScanAt, website.NextScanAt), ct);
            if (moved == 0)
            {
                continue;
            }

            var (result, _) = await queue.AddAsync(website, website.ScanCadence, ct);
            if (result != QueueResult.Queued)
            {
                logger.LogInformation("Scheduled scan of website {WebsiteId} skipped: {Reason}", website.Id, result);
            }
        }
        db.ChangeTracker.Clear();
    }

    /// <returns>False when no scan can start now.</returns>
    public async Task<bool> RunNextAsync(CancellationToken ct)
    {
        await FailAbandonedAsync(ct);

        var scan = await ClaimAsync(ct);
        if (scan is null)
        {
            return false;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(MaxDuration);
        try
        {
            await RunAsync(scan, timeout.Token);
        }
        catch (ScanCancelledException)
        {
            logger.LogInformation("Scan {ScanId} was cancelled", scan.Id);
        }
        catch (ScanStoppedException ex)
        {
            await FailAsync(scan, ex.Message);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // the server is shutting down: put the scan back so it starts again later
            await Running(scan).ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Status, ScanStatus.Queued).SetProperty(x => x.ProgressPct, 0), CancellationToken.None);
            throw;
        }
        catch (OperationCanceledException)
        {
            await FailAsync(scan, "The scan took too long and was stopped.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Scan {ScanId} failed", scan.Id);
            await FailAsync(scan, "Something went wrong on our side. Please start the scan again.");
        }
        return true;
    }

    private async Task<SecurityScan?> ClaimAsync(CancellationToken ct)
    {
        while (true)
        {
            var scan = await db.SecurityScans.AsNoTracking()
                .Include(s => s.Website!.Scope)
                .Where(s => s.Status == ScanStatus.Queued)
                // Two organizations can own the same domain. Their scans take turns, so the site never gets double the requests.
                .Where(s => !db.SecurityScans.Any(r => r.Status == ScanStatus.Running && r.Website!.Domain == s.Website!.Domain))
                .OrderBy(s => s.CreatedAt).ThenBy(s => s.Id)
                .FirstOrDefaultAsync(ct);
            if (scan is null)
            {
                return null;
            }

            // Two workers can read the same row. Only one of them changes it from queued to running.
            var claimed = await db.SecurityScans.Where(s => s.Id == scan.Id && s.Status == ScanStatus.Queued)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, ScanStatus.Running).SetProperty(x => x.StartedAt, Now), ct);
            if (claimed == 1)
            {
                return scan;
            }
        }
    }

    private async Task RunAsync(SecurityScan scan, CancellationToken ct)
    {
        var website = scan.Website!;

        // The permission is checked again now: it can expire or be withdrawn while the scan waits.
        if (!website.CanBeTested(Now))
        {
            throw new ScanStoppedException("The authorization for this website is no longer valid.");
        }

        var scope = website.Scope!;
        var latest = await LatestFindingsAsync(website.Id, ct);
        var target = new ScanTarget(
            website.Domain,
            new ScopeRules(website.Domain, scope.Included, scope.Excluded),
            scope.TestLevel,
            scope.AuthorizationExpiresAt,
            latest.Where(f => f.IsOpen).Select(f => f.Key).ToHashSet());

        var output = await engine.RunAsync(target, percent => ReportProgressAsync(scan, percent, ct), ct);
        var rows = FindingLifecycle.Apply(scan, output.Findings, latest, output.CheckedAgain, Now);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var finished = await Running(scan).ExecuteUpdateAsync(s => s
            .SetProperty(x => x.Status, ScanStatus.Completed)
            .SetProperty(x => x.ProgressPct, 100)
            .SetProperty(x => x.CompletedAt, Now), ct);
        if (finished == 0)
        {
            throw new ScanCancelledException();
        }
        db.Findings.AddRange(rows);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    /// <summary>The newest row of every problem this website ever had.</summary>
    private async Task<List<Finding>> LatestFindingsAsync(Guid websiteId, CancellationToken ct)
    {
        var all = await db.Findings
            .Where(f => f.WebsiteId == websiteId)
            .Select(f => new { f.Id, f.Title, f.AffectedAsset, f.Scan!.CycleNumber })
            .ToListAsync(ct);
        var ids = all.GroupBy(f => (f.Title, f.AffectedAsset)).Select(g => g.MaxBy(f => f.CycleNumber)!.Id).ToList();
        return await db.Findings.AsNoTracking().Where(f => ids.Contains(f.Id)).ToListAsync(ct);
    }

    /// <summary>Saves the progress, and stops the scan as soon as the client cancels it.</summary>
    private async Task ReportProgressAsync(SecurityScan scan, int percent, CancellationToken ct)
    {
        if (await Running(scan).ExecuteUpdateAsync(s => s.SetProperty(x => x.ProgressPct, percent), ct) == 0
            && !await Running(scan).AnyAsync(ct))
        {
            throw new ScanCancelledException();
        }
    }

    private Task FailAsync(SecurityScan scan, string reason) => Running(scan).ExecuteUpdateAsync(s => s
        .SetProperty(x => x.Status, ScanStatus.Failed)
        .SetProperty(x => x.FailureReason, reason)
        .SetProperty(x => x.CompletedAt, Now), CancellationToken.None);

    /// <summary>A server that crashed can't finish its scan, and an unfinished scan blocks the next one.</summary>
    private async Task FailAbandonedAsync(CancellationToken ct)
    {
        // Read first: an UPDATE by status would lock the scans that are running now, and one of them may be saving its result.
        var limit = Now - MaxDuration - TimeSpan.FromMinutes(10);
        var abandoned = await db.SecurityScans.AsNoTracking().Where(s => s.Status == ScanStatus.Running && s.StartedAt < limit).ToListAsync(ct);
        foreach (var scan in abandoned)
        {
            await FailAsync(scan, "The scan stopped before it finished. Please start it again.");
        }
    }

    private IQueryable<SecurityScan> Running(SecurityScan scan) =>
        db.SecurityScans.Where(s => s.Id == scan.Id && s.Status == ScanStatus.Running);

    private sealed class ScanCancelledException : Exception;
}
