using Microsoft.EntityFrameworkCore;
using Penloop.Api.Common;
using Penloop.Api.Features.Websites;
using Penloop.Domain.Entities;
using Penloop.Domain.Enums;
using Penloop.Domain.Rules;
using Penloop.Infrastructure.Persistence;
using Penloop.Infrastructure.Services;

namespace Penloop.Api.Features.Scans;

public sealed class ScansService(PenloopDbContext db, ScanQueue queue, CurrentUser user, TimeProvider clock)
{
    private const int MaxPageSize = 100;

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    private IQueryable<SecurityScan> Mine => db.SecurityScans.Where(s => s.Website!.OrganizationId == user.OrganizationId);

    public async Task<ScanResponse> StartAsync(Guid websiteId, ScanCadence cadence, CancellationToken ct)
    {
        var website = await FindWebsiteAsync(websiteId, ct);
        if (cadence != ScanCadence.OneTime)
        {
            if (cadence == ScanCadence.Weekly && !PlanCatalog.Get(website.Organization!.PlanTier).WeeklyScans)
            {
                throw ApiException.Forbidden("Weekly scans are part of the Advanced plan. The Basic plan repeats monthly.");
            }
            website.Repeat(cadence, Now); // saved together with the scan
        }

        var scan = Require(await queue.AddAsync(website, cadence, ct));
        return await GetAsync(scan.Id, ct);
    }

    public async Task StopScheduleAsync(Guid websiteId, CancellationToken ct)
    {
        var website = await FindWebsiteAsync(websiteId, ct);
        website.Repeat(ScanCadence.OneTime, Now);
        await db.SaveChangesAsync(ct);
    }

    public async Task<ScanResponse> GetAsync(Guid id, CancellationToken ct) =>
        (await ToResponsesAsync(Mine.Where(s => s.Id == id), ct)).FirstOrDefault() ?? throw ApiException.NotFound("The scan");

    public async Task<IReadOnlyList<ScanResponse>> HistoryAsync(Guid websiteId, int page, int pageSize, CancellationToken ct)
    {
        await FindWebsiteAsync(websiteId, ct);
        page = Math.Clamp(page, 1, 10_000);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);
        return await ToResponsesAsync(
            Mine.Where(s => s.WebsiteId == websiteId).OrderByDescending(s => s.CycleNumber).Skip((page - 1) * pageSize).Take(pageSize), ct);
    }

    public async Task<ScanResponse> CancelAsync(Guid id, CancellationToken ct)
    {
        await GetAsync(id, ct);
        var cancelled = await Mine
            .Where(s => s.Id == id && (s.Status == ScanStatus.Queued || s.Status == ScanStatus.Running))
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, ScanStatus.Cancelled).SetProperty(x => x.CompletedAt, Now), ct);
        if (cancelled == 0)
        {
            throw ApiException.Conflict("This scan has already finished.");
        }
        return await GetAsync(id, ct);
    }

    /// <summary>Turns a refusal of the queue into an answer for the client.</summary>
    public static SecurityScan Require((QueueResult Result, SecurityScan? Scan) added) => added.Result switch
    {
        QueueResult.Queued => added.Scan!,
        QueueResult.NotVerified => throw ApiException.Conflict("Verify the domain before you start a scan."),
        QueueResult.NotAuthorized => throw ApiException.Conflict("The authorization is missing or has expired. Save the scope again to continue."),
        _ => throw ApiException.Conflict("A scan is already running for this website.")
    };

    private async Task<Website> FindWebsiteAsync(Guid id, CancellationToken ct) =>
        await db.Websites.Include(w => w.Scope).Include(w => w.Organization)
            .FirstOrDefaultAsync(w => w.Id == id && w.OrganizationId == user.OrganizationId, ct) ?? throw ApiException.NotFound("The website");

    private async Task<List<ScanResponse>> ToResponsesAsync(IQueryable<SecurityScan> query, CancellationToken ct)
    {
        var scans = await query.AsNoTracking().Include(s => s.Website).ToListAsync(ct);
        var ids = scans.Select(s => s.Id).ToList();
        var counts = await db.Findings.Where(f => ids.Contains(f.ScanId))
            .GroupBy(f => new { f.ScanId, f.Severity, f.LifecycleState })
            .Select(g => new { g.Key.ScanId, g.Key.Severity, g.Key.LifecycleState, Count = g.Count() })
            .ToListAsync(ct);

        return scans.Select(s =>
        {
            var mine = counts.Where(c => c.ScanId == s.Id).ToList();
            int State(FindingLifecycleState state) => mine.Where(c => c.LifecycleState == state).Sum(c => c.Count);
            var done = s.Status == ScanStatus.Completed;
            return new ScanResponse(
                s.Id, s.WebsiteId, s.Website!.Domain, s.CycleNumber, s.Cadence, s.Status, s.ProgressPct, s.FailureReason,
                s.CreatedAt, s.StartedAt, s.CompletedAt,
                done ? SeverityCounts.From(mine.Where(c => c.LifecycleState != FindingLifecycleState.VerifiedClean)
                    .GroupBy(c => c.Severity).ToDictionary(g => g.Key, g => g.Sum(c => c.Count))) : null,
                done ? new LifecycleCounts(State(FindingLifecycleState.New), State(FindingLifecycleState.StillOpen),
                    State(FindingLifecycleState.Regression), State(FindingLifecycleState.VerifiedClean)) : null);
        }).ToList();
    }
}
