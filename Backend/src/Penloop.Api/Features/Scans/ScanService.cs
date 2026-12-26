using Microsoft.EntityFrameworkCore;
using Penloop.Domain.Findings;
using Penloop.Domain.Projects;
using Penloop.Domain.Scans;
using Penloop.Domain.Workers;
using Penloop.Infrastructure.Audit;
using Penloop.Infrastructure.Common;
using Penloop.Infrastructure.Persistence;

namespace Penloop.Api.Features.Scans;

/// <summary>Scans as the client sees them. Every query goes through the tenant filter.</summary>
public sealed class ScanService(
    AppDbContext db,
    TenantContext tenant,
    ScanGate gate,
    ScanResults results,
    ScanCanceller canceller,
    AuditTrail audit,
    IScanNotifier notifier,
    TimeProvider clock) : IScanService
{
    public async Task<Result<ScanResponse>> StartAsync(Guid projectId, CancellationToken ct)
    {
        if (!await db.Projects.AnyAsync(p => p.Id == projectId, ct))
        {
            return Error.NotFound("Project");
        }

        var now = clock.GetUtcNow();
        var permit = await gate.CheckAsync(projectId, now, ct);
        if (!permit.Succeeded)
        {
            audit.Add("scan.refused", "project", projectId, tenant.RequiredOrgId, new { reason = permit.Error!.Code });
            await db.SaveChangesAsync(ct);
            return permit.Error;
        }

        var scan = Scan.Queue(permit.Value!.Authorization, permit.Value.Methodology.Id, ScanTrigger.Manual, tenant.RequiredUserId, null, now);
        db.Scans.Add(scan);
        audit.Add("scan.queued", "scan", scan.Id, scan.OrgId, new
        {
            projectId,
            authorizationId = scan.AuthorizationId,
            methodology = permit.Value.Methodology.Version,
            profile = scan.Profile.ToString()
        });

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsDuplicateKey())
        {
            // two clicks at once: the filtered unique index let only one through
            return Error.Conflict("scan_already_running", "A scan of this project is already queued or running.");
        }

        await notifier.ScanChangedAsync(scan.OrgId, scan.ProjectId, scan.Id, scan.Status, scan.Stage, ct);
        return await ToResponseAsync(scan, ct);
    }

    public async Task<Result<ScanResponse>> GetAsync(Guid scanId, CancellationToken ct)
    {
        var scan = await db.Scans.AsNoTracking().FirstOrDefaultAsync(s => s.Id == scanId, ct);
        return scan is null ? Error.NotFound("Scan") : await ToResponseAsync(scan, ct);
    }

    public Task<Result<ScanResponse>> CancelAsync(Guid scanId, CancellationToken ct) =>
        canceller.RunWithRetryAsync(() => CancelOnceAsync(scanId, ct), ct);

    private async Task<Result<ScanResponse>> CancelOnceAsync(Guid scanId, CancellationToken ct)
    {
        var scan = await db.Scans.FirstOrDefaultAsync(s => s.Id == scanId, ct);
        if (scan is null)
        {
            return Error.NotFound("Scan");
        }
        if (scan.IsFinished)
        {
            return Error.Conflict("scan_finished", $"The scan is already {scan.Status.ToString().ToLowerInvariant()}.");
        }

        var now = clock.GetUtcNow();
        if (scan.RequestCancel(now) && scan.WorkerId is { } workerId)
        {
            db.WorkerCommands.Add(WorkerCommand.Create(workerId, WorkerCommandType.StopScan, scan.Id, tenant.RequiredUserId, now));
        }
        audit.Add("scan.cancel_requested", "scan", scan.Id, scan.OrgId);
        await db.SaveChangesAsync(ct); // a worker saving the same scan at once → the retry above starts over

        await notifier.ScanChangedAsync(scan.OrgId, scan.ProjectId, scan.Id, scan.Status, scan.Stage, ct);
        return await ToResponseAsync(scan, ct);
    }

    public async Task<Result<PagedResult<ScanListItem>>> ListForProjectAsync(Guid projectId, ScanHistoryQuery query, CancellationToken ct)
    {
        if (!await db.Projects.AnyAsync(p => p.Id == projectId, ct))
        {
            return Error.NotFound("Project");
        }

        var scans = db.Scans.AsNoTracking().Where(s => s.ProjectId == projectId);
        if (query.Status is { } status) scans = scans.Where(s => s.Status == status);
        if (query.From is { } from) scans = scans.Where(s => s.QueuedAt >= from);
        if (query.To is { } to) scans = scans.Where(s => s.QueuedAt < to);

        return await scans
            .OrderByDescending(s => s.QueuedAt).ThenByDescending(s => s.Id)
            .Select(s => new ScanListItem(s.Id, s.Status, s.Stage, s.Trigger, s.IsBaseline, s.QueuedAt, s.FinishedAt, s.Summary))
            .ToPagedAsync(new PageQuery(query.Page, query.PageSize), ct);
    }

    public async Task<Result<ScanResultResponse>> GetResultAsync(Guid scanId, CancellationToken ct)
    {
        var scan = await db.Scans.AsNoTracking().FirstOrDefaultAsync(s => s.Id == scanId, ct);
        if (scan is null)
        {
            return Error.NotFound("Scan");
        }
        if (scan.Status != ScanStatus.Completed)
        {
            return Error.Conflict("scan_not_completed", "Results are ready once the scan completes.");
        }

        var previous = await results.PreviousCompletedAsync(scan, ct);

        var rows = await (
                from sf in db.ScanFindings.AsNoTracking()
                join f in db.Findings.AsNoTracking() on sf.FindingId equals f.Id
                where sf.ScanId == scanId && sf.Status != FindingStatus.Persistent
                // severity is stored as text; rank it so Critical comes first, not alphabetically
                orderby (sf.Severity == Severity.Critical ? 4 : sf.Severity == Severity.High ? 3
                    : sf.Severity == Severity.Medium ? 2 : sf.Severity == Severity.Low ? 1 : 0) descending, sf.Title
                select new FindingBrief(sf.Id, f.Id, sf.Title, sf.Severity, f.Asset, f.Endpoint, sf.Status))
            .Take(300)
            .ToListAsync(ct);
        var persistent = await db.ScanFindings.CountAsync(sf => sf.ScanId == scanId && sf.Status == FindingStatus.Persistent, ct);

        return new ScanResultResponse(
            scan.Id,
            scan.Status,
            scan.IsBaseline,
            previous?.Id,
            scan.Summary,
            persistent,
            rows.Where(r => r.Status == FindingStatus.New).ToList(),
            rows.Where(r => r.Status == FindingStatus.Fixed).ToList(),
            rows.Where(r => r.Status == FindingStatus.Regression).ToList());
    }

    private async Task<ScanResponse> ToResponseAsync(Scan scan, CancellationToken ct)
    {
        var version = await db.MethodologyVersions.AsNoTracking()
            .Where(v => v.Id == scan.MethodologyVersionId).Select(v => v.Version).FirstAsync(ct);
        return ToResponse(scan, version, await IsWaitingForExpertAsync(scan.Id, ct));
    }

    /// <summary>WAITING_FOR_HUMAN_REVIEW in the spec: derived from an open expert request, not stored twice.</summary>
    private Task<bool> IsWaitingForExpertAsync(Guid scanId, CancellationToken ct) =>
        db.ExpertRequests.AnyAsync(r => r.ScanId == scanId
            && (r.Status == Domain.ExpertReviews.ExpertRequestStatus.Open
                || r.Status == Domain.ExpertReviews.ExpertRequestStatus.Assigned
                || r.Status == Domain.ExpertReviews.ExpertRequestStatus.InReview), ct);

    internal static ScanResponse ToResponse(Scan s, string methodologyVersion, bool waitingForHumanReview) => new(
        s.Id, s.ProjectId, s.Status, s.Stage, ScanProgress.Percent(s.Status, s.Stage), s.Profile, s.Trigger,
        methodologyVersion, s.IsBaseline, waitingForHumanReview, s.QueuedAt, s.StartedAt, s.FinishedAt, s.FailureReason, s.Summary);
}
