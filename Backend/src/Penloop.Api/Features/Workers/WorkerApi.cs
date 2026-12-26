using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Penloop.Api.Features.Scans;
using Penloop.Domain.Findings;
using Penloop.Domain.Methodology;
using Penloop.Domain.Projects;
using Penloop.Domain.Reports;
using Penloop.Domain.Scans;
using Penloop.Domain.Workers;
using Penloop.Infrastructure.Audit;
using Penloop.Infrastructure.Common;
using Penloop.Infrastructure.Persistence;

namespace Penloop.Api.Features.Workers;

/// <summary>
/// What workers call on /internal/*. Workers have no tenant, so queries ignore the tenant filter,
/// and every scan action checks that the scan is assigned to the calling worker (otherwise 404).
/// </summary>
public sealed class WorkerApi(
    AppDbContext db,
    WorkerContext worker,
    ScanResults results,
    AuditTrail audit,
    IScanNotifier notifier,
    IEnumerable<IScanFinishedHandler> finishedHandlers,
    TimeProvider clock,
    ILogger<WorkerApi> logger) : IWorkerApi
{
    private const int MaxClaimAttempts = 5;

    public async Task<HeartbeatResponse> HeartbeatAsync(HeartbeatRequest request, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var self = await db.Workers.FirstAsync(w => w.Id == worker.RequiredWorkerId, ct);
        self.Heartbeat(request.Load, request.CpuPercent, request.MemoryMb, request.Version, request.CurrentScanId, now);

        var commands = await db.WorkerCommands
            .Where(c => c.WorkerId == self.Id && c.Status == WorkerCommandStatus.Pending)
            .OrderBy(c => c.CreatedAt)
            .ToListAsync(ct);
        foreach (var command in commands)
        {
            command.MarkDelivered(now);
        }

        await db.SaveChangesAsync(ct);
        return new HeartbeatResponse(commands.Select(c => new WorkerCommandMessage(c.Id, c.Type, c.ScanId)).ToList());
    }

    public async Task<ScanJob?> ClaimAsync(CancellationToken ct)
    {
        var self = await db.Workers.FirstAsync(w => w.Id == worker.RequiredWorkerId, ct);
        if (self.CurrentScanId is { } current
            && await db.Scans.IgnoreQueryFilters().AnyAsync(s => s.Id == current && s.Status == ScanStatus.Running, ct))
        {
            return null; // one scan at a time per worker
        }

        for (var attempt = 0; attempt < MaxClaimAttempts; attempt++)
        {
            var now = clock.GetUtcNow();
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            // UPDLOCK holds the row until commit; READPAST lets other workers skip it instead of
            // waiting, so two workers never claim the same scan and neither blocks the other.
            var scan = await db.Scans
                .FromSqlRaw("SELECT TOP (1) * FROM [scans] WITH (UPDLOCK, READPAST, ROWLOCK) WHERE [Status] = 'Queued' ORDER BY [QueuedAt]")
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(ct);
            if (scan is null)
            {
                return null;
            }

            var authorization = await db.ScanAuthorizations.IgnoreQueryFilters().AsNoTracking()
                .FirstAsync(a => a.Id == scan.AuthorizationId, ct);
            var domain = await db.Domains.IgnoreQueryFilters().AsNoTracking().FirstAsync(d => d.ProjectId == scan.ProjectId, ct);

            // Re-checked at the last moment: permission may have gone while the scan waited in the queue.
            if (!authorization.IsActive(now) || !domain.IsVerified || authorization.Hostname != domain.Hostname)
            {
                scan.Fail("The authorization was no longer valid when the scan was about to start.", now);
                audit.AddForWorker(self.Id, "scan.failed", "scan", scan.Id, scan.OrgId, new { reason = "authorization_not_valid_at_start" });
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                await notifier.ScanChangedAsync(scan.OrgId, scan.ProjectId, scan.Id, scan.Status, scan.Stage, ct);
                continue;
            }

            scan.Claim(self.Id, now);
            self.AssignScan(scan.Id);
            audit.AddForWorker(self.Id, "scan.claimed", "scan", scan.Id, scan.OrgId);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            await notifier.ScanChangedAsync(scan.OrgId, scan.ProjectId, scan.Id, scan.Status, scan.Stage, ct);

            var version = await db.MethodologyVersions.AsNoTracking().FirstAsync(v => v.Id == scan.MethodologyVersionId, ct);
            var tests = await db.MethodologyTests.AsNoTracking()
                .Where(t => t.VersionId == version.Id && (scan.Profile == Domain.Authorizations.TestProfile.Advanced || !t.AdvancedOnly))
                .OrderBy(t => t.TestId)
                .Select(t => new JobTest(t.TestId, t.Name, t.Category, t.OwaspMapping, t.Conditions, t.EvidenceRequirements))
                .ToListAsync(ct);

            return new ScanJob(scan.Id, domain.Hostname, authorization.InScope, authorization.OutOfScope,
                scan.Profile, authorization.RulesOfEngagement, version.Version, tests);
        }

        return null;
    }

    public async Task<Result<ProgressResponse>> ProgressAsync(Guid scanId, ProgressRequest request, CancellationToken ct)
    {
        var scan = await OwnScanAsync(scanId, ct);
        if (scan is null)
        {
            return Error.NotFound("Scan");
        }
        if (scan.Status == ScanStatus.Cancelling)
        {
            return new ProgressResponse(CancelRequested: true);
        }
        if (scan.Status != ScanStatus.Running)
        {
            return Error.Conflict("scan_not_running", $"The scan is {scan.Status}.");
        }
        if (await StopIfPermissionGoneAsync(scan, ct))
        {
            return new ProgressResponse(CancelRequested: true);
        }

        var stageChanged = scan.Stage != request.Stage;
        scan.AdvanceTo(request.Stage, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);

        if (stageChanged)
        {
            await notifier.ScanChangedAsync(scan.OrgId, scan.ProjectId, scan.Id, scan.Status, scan.Stage, ct);
        }
        return new ProgressResponse(CancelRequested: false);
    }

    public async Task<Result<ReportFindingsResponse>> ReportFindingsAsync(Guid scanId, ReportFindingsRequest request, CancellationToken ct)
    {
        var scan = await OwnScanAsync(scanId, ct);
        if (scan is null)
        {
            return Error.NotFound("Scan");
        }
        if (scan.Status != ScanStatus.Running)
        {
            return Error.Conflict("scan_not_running", $"Findings are accepted only while the scan runs; it is {scan.Status}.");
        }

        if (await StopIfPermissionGoneAsync(scan, ct))
        {
            return Error.Conflict("authorization_not_active", "The authorization of this scan is no longer active. Stop the scan.");
        }

        var authorization = await db.ScanAuthorizations.IgnoreQueryFilters().AsNoTracking().FirstAsync(a => a.Id == scan.AuthorizationId, ct);
        var tests = await db.MethodologyTests.AsNoTracking()
            .Where(t => t.VersionId == scan.MethodologyVersionId)
            .ToDictionaryAsync(t => t.TestId, ct);

        // Check the whole batch first. A finding on a host outside the signed scope means the worker
        // tested something it had no permission to test: refuse it loudly rather than store it.
        var prepared = new List<(ReportedFinding Report, MethodologyTest Test, string Asset, string Fingerprint)>();
        foreach (var report in request.Findings)
        {
            var testId = report.TestId.Trim().ToUpperInvariant();
            if (!tests.TryGetValue(testId, out var test))
            {
                return Error.Validation("testId", $"{report.TestId} is not a test of this scan's methodology version.");
            }
            if (!Hostname.TryNormalize(report.Asset, out var asset) || !authorization.Covers(asset))
            {
                logger.LogWarning("Worker {WorkerId} reported a finding outside the scope of scan {ScanId}: {Asset}",
                    worker.RequiredWorkerId, scan.Id, report.Asset);
                audit.AddForWorker(worker.RequiredWorkerId, "finding.rejected_out_of_scope", "scan", scan.Id, scan.OrgId, new { report.Asset });
                await db.SaveChangesAsync(ct);
                return Error.Validation("asset", $"{report.Asset} is outside the signed scope of this scan.");
            }
            if (test.AdvancedOnly && scan.Profile != Domain.Authorizations.TestProfile.Advanced)
            {
                return Error.Validation("testId", $"{test.TestId} needs the Advanced profile, and this scan is Basic.");
            }
            prepared.Add((report, test, asset, FindingFingerprint.Compute(asset, report.Endpoint, report.Parameter, testId)));
        }

        var fingerprints = prepared.Select(p => p.Fingerprint).Distinct().ToList();
        var known = await db.Findings.IgnoreQueryFilters()
            .Where(f => f.ProjectId == scan.ProjectId && fingerprints.Contains(f.Fingerprint))
            .ToDictionaryAsync(f => f.Fingerprint, ct);
        var alreadyInScan = (await db.ScanFindings.IgnoreQueryFilters()
            .Where(sf => sf.ScanId == scan.Id && known.Values.Select(f => f.Id).Contains(sf.FindingId))
            .Select(sf => sf.FindingId)
            .ToListAsync(ct)).ToHashSet();

        var now = clock.GetUtcNow();
        int accepted = 0, duplicates = 0;
        foreach (var (report, test, asset, fingerprint) in prepared)
        {
            if (!known.TryGetValue(fingerprint, out var finding))
            {
                finding = Finding.Discover(scan.OrgId, scan.ProjectId, test.TestId, test.Category, asset, report.Endpoint, report.Parameter, scan.Id, now);
                db.Findings.Add(finding);
                known[fingerprint] = finding;
            }
            else
            {
                finding.SeenIn(scan.Id, now);
            }

            if (!alreadyInScan.Add(finding.Id))
            {
                duplicates++;
                continue;
            }

            var evidence = report.Evidence is null
                ? null
                : new Evidence(report.Evidence.Request, report.Evidence.Response, report.Evidence.Payload, report.Evidence.Notes, report.Evidence.ScreenshotUrls);
            db.ScanFindings.Add(ScanFinding.Detected(finding, scan.Id, report.Severity, report.Title, report.Description,
                report.Impact, report.Remediation, report.HttpMethod, evidence, FindingSource.Automated, null, now));
            accepted++;
        }

        scan.AdvanceTo(scan.Stage ?? ScanStage.Testing, now); // counts as progress
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsDuplicateKey())
        {
            return Error.Conflict("findings_batch_overlap", "Another batch for this scan saved the same finding at the same time. Send this batch again.");
        }

        return new ReportFindingsResponse(accepted, duplicates);
    }

    public async Task<Result> CompleteAsync(Guid scanId, CompleteScanRequest request, CancellationToken ct)
    {
        var scan = await OwnScanAsync(scanId, ct);
        if (scan is null)
        {
            return Error.NotFound("Scan");
        }
        if (scan.Status != ScanStatus.Running)
        {
            return Error.Conflict("scan_not_running", $"The scan is {scan.Status}.");
        }

        await results.CompleteAsync(scan, Fingerprints(request.Tested), clock.GetUtcNow(), ct);
        await ReleaseAsync(scan, ct);
        audit.AddForWorker(worker.RequiredWorkerId, "scan.completed", "scan", scan.Id, scan.OrgId, new { summary = scan.Summary });
        await db.SaveChangesAsync(ct);

        await AfterFinishAsync(scan, ct);
        return Result.Success;
    }

    public async Task<Result> FailAsync(Guid scanId, FailScanRequest request, CancellationToken ct)
    {
        var scan = await OwnScanAsync(scanId, ct);
        if (scan is null)
        {
            return Error.NotFound("Scan");
        }
        if (scan.IsFinished)
        {
            return Error.Conflict("scan_finished", $"The scan is already {scan.Status}.");
        }

        scan.Fail(request.Reason, clock.GetUtcNow());
        await ReleaseAsync(scan, ct);
        audit.AddForWorker(worker.RequiredWorkerId, "scan.failed", "scan", scan.Id, scan.OrgId, new { reason = scan.FailureReason });
        await db.SaveChangesAsync(ct);

        await AfterFinishAsync(scan, ct);
        return Result.Success;
    }

    public async Task<Result> ConfirmCancelledAsync(Guid scanId, CancellationToken ct)
    {
        var scan = await OwnScanAsync(scanId, ct);
        if (scan is null)
        {
            return Error.NotFound("Scan");
        }
        if (scan.Status == ScanStatus.Cancelled)
        {
            return Result.Success; // the worker repeated itself
        }
        if (scan.Status != ScanStatus.Cancelling)
        {
            return Error.Conflict("scan_not_cancelling", $"The scan is {scan.Status}; nobody asked to cancel it.");
        }

        scan.ConfirmCancelled(clock.GetUtcNow());
        await ReleaseAsync(scan, ct);
        audit.AddForWorker(worker.RequiredWorkerId, "scan.cancelled", "scan", scan.Id, scan.OrgId);
        await db.SaveChangesAsync(ct);

        await notifier.ScanChangedAsync(scan.OrgId, scan.ProjectId, scan.Id, scan.Status, scan.Stage, ct);
        return Result.Success;
    }

    /// <summary>
    /// Checked on every progress call and findings batch. Closes the gap where a scan is claimed
    /// just before its authorization is revoked (the revoke saw no active scan to stop), and stops
    /// a scan whose authorization expired while it ran.
    /// </summary>
    private async Task<bool> StopIfPermissionGoneAsync(Scan scan, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var authorization = await db.ScanAuthorizations.IgnoreQueryFilters().AsNoTracking()
            .FirstAsync(a => a.Id == scan.AuthorizationId, ct);
        if (authorization.IsActive(now))
        {
            return false;
        }

        scan.RequestCancel(now);
        audit.AddForWorker(worker.RequiredWorkerId, "scan.cancel_requested", "scan", scan.Id, scan.OrgId,
            new { reason = authorization.RevokedAt is null ? "authorization_expired" : "authorization_revoked", automatic = true });
        await db.SaveChangesAsync(ct);
        await notifier.ScanChangedAsync(scan.OrgId, scan.ProjectId, scan.Id, scan.Status, scan.Stage, ct);
        return true;
    }

    /// <summary>The key a finding reported at the same place would get, so the two can be matched.</summary>
    private static HashSet<string> Fingerprints(IEnumerable<TestedPlace> tested)
    {
        var fingerprints = new HashSet<string>();
        foreach (var place in tested)
        {
            if (Hostname.TryNormalize(place.Asset, out var asset))
            {
                fingerprints.Add(FindingFingerprint.Compute(asset, place.Endpoint, place.Parameter, place.TestId));
            }
        }
        return fingerprints;
    }

    private Task<Scan?> OwnScanAsync(Guid scanId, CancellationToken ct) =>
        db.Scans.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.Id == scanId && s.WorkerId == worker.RequiredWorkerId, ct);

    private async Task ReleaseAsync(Scan scan, CancellationToken ct)
    {
        var self = await db.Workers.FirstAsync(w => w.Id == worker.RequiredWorkerId, ct);
        self.ReleaseScan(scan.Id);
    }

    private async Task AfterFinishAsync(Scan scan, CancellationToken ct)
    {
        await notifier.ScanChangedAsync(scan.OrgId, scan.ProjectId, scan.Id, scan.Status, scan.Stage, ct);
        foreach (var handler in finishedHandlers)
        {
            await handler.OnScanFinishedAsync(scan.Id, ct);
        }
    }
}
