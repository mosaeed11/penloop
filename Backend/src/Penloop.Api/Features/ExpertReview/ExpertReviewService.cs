using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Penloop.Api.Features.Notifications;
using Penloop.Domain.ExpertReviews;
using Penloop.Domain.Findings;
using Penloop.Domain.Methodology;
using Penloop.Domain.Notifications;
using Penloop.Domain.Projects;
using Penloop.Domain.Scans;
using Penloop.Infrastructure.Audit;
using Penloop.Infrastructure.Common;
using Penloop.Infrastructure.Persistence;

namespace Penloop.Api.Features.ExpertReview;

/// <summary>What the expert receives: a frozen copy of the permission and the automated results.</summary>
public sealed record AssessmentPackage(
    string ProjectName,
    string Hostname,
    IReadOnlyList<string> InScope,
    IReadOnlyList<string> OutOfScope,
    string Profile,
    string RulesOfEngagement,
    DateTimeOffset AuthorizationExpiresAt,
    string MethodologyVersion,
    DateTimeOffset? ScanFinishedAt,
    string? ClientNotes,
    IReadOnlyList<PackageFinding> Findings);

public sealed record PackageFinding(Guid ScanFindingId, string Title, string Severity, string? Status, string TestId, string Asset, string Endpoint, string? Parameter, bool MarkedFalsePositiveByClient);

/// <summary>Expert review from the client's side: ask for it, follow it, talk to the expert.</summary>
public sealed class ExpertReviewService(
    AppDbContext db,
    TenantContext tenant,
    AuditTrail audit,
    UserNotifier notifier,
    TimeProvider clock) : IExpertReviewService
{
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Result<ExpertReviewResponse>> CreateAsync(Guid projectId, CreateExpertReviewRequest request, CancellationToken ct)
    {
        var project = await db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == projectId, ct);
        if (project is null)
        {
            return Error.NotFound("Project");
        }

        var scan = request.ScanId is { } scanId
            ? await db.Scans.AsNoTracking().FirstOrDefaultAsync(s => s.Id == scanId && s.ProjectId == projectId, ct)
            : await db.Scans.AsNoTracking().Where(s => s.ProjectId == projectId && s.Status == ScanStatus.Completed)
                .OrderByDescending(s => s.FinishedAt).FirstOrDefaultAsync(ct);
        if (scan is null)
        {
            return request.ScanId is null
                ? Error.Conflict("no_completed_scan", "Run a scan first; the expert reviews its results.")
                : Error.NotFound("Scan");
        }
        if (scan.Status != ScanStatus.Completed)
        {
            return Error.Conflict("scan_not_completed", "An expert can review a scan once it completes.");
        }

        var now = clock.GetUtcNow();
        var authorization = await db.ScanAuthorizations.AsNoTracking().FirstAsync(a => a.Id == scan.AuthorizationId, ct);
        if (!authorization.IsActive(now))
        {
            // the expert tests by hand under the same signed permission
            return Error.Forbidden("authorization_expired", "The authorization of this scan is no longer active. Sign a new one first.");
        }

        var package = new AssessmentPackage(
            project.Name,
            authorization.Hostname,
            authorization.InScope,
            authorization.OutOfScope,
            authorization.Profile.ToString(),
            authorization.RulesOfEngagement,
            authorization.ExpiresAt,
            await db.MethodologyVersions.AsNoTracking().Where(v => v.Id == scan.MethodologyVersionId).Select(v => v.Version).FirstAsync(ct),
            scan.FinishedAt,
            request.Notes,
            await (from sf in db.ScanFindings.AsNoTracking()
                   join f in db.Findings.AsNoTracking() on sf.FindingId equals f.Id
                   where sf.ScanId == scan.Id && sf.Status != FindingStatus.Fixed
                   select new PackageFinding(sf.Id, sf.Title, sf.Severity.ToString(), sf.Status.ToString(), f.TestId, f.Asset, f.Endpoint, f.Parameter, f.IsFalsePositive))
                .ToListAsync(ct));

        var expertRequest = ExpertRequest.Create(scan.OrgId, projectId, scan.Id, request.Notes, JsonSerializer.Serialize(package, Json), tenant.RequiredUserId, now);
        db.ExpertRequests.Add(expertRequest);
        audit.Add("expert_request.created", "expert_request", expertRequest.Id, expertRequest.OrgId, new { projectId, scanId = scan.Id });
        await notifier.ToRoleAsync(PlatformRoles.PlatformAdmin, NotificationType.ExpertReviewRequested,
            $"New expert review request for {project.Name}", new { expertRequestId = expertRequest.Id });

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsDuplicateKey())
        {
            return Error.Conflict("expert_review_open", "This scan already has an open expert review.");
        }

        return await GetAsync(expertRequest.Id, ct);
    }

    public async Task<Result<IReadOnlyList<ExpertReviewListItem>>> ListForProjectAsync(Guid projectId, CancellationToken ct)
    {
        if (!await db.Projects.AnyAsync(p => p.Id == projectId, ct))
        {
            return Error.NotFound("Project");
        }
        return await db.ExpertRequests.AsNoTracking()
            .Where(r => r.ProjectId == projectId)
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new ExpertReviewListItem(r.Id, r.ScanId, r.Status, r.CreatedAt, r.CompletedAt))
            .ToListAsync(ct);
    }

    public async Task<Result<ExpertReviewResponse>> GetAsync(Guid requestId, CancellationToken ct)
    {
        var request = await db.ExpertRequests.AsNoTracking().FirstOrDefaultAsync(r => r.Id == requestId, ct);
        return request is null ? Error.NotFound("Expert review") : await ToResponseAsync(db, request, ct);
    }

    public async Task<Result<ExpertMessageView>> SendMessageAsync(Guid requestId, ExpertMessageRequest body, CancellationToken ct)
    {
        var request = await db.ExpertRequests.AsNoTracking().FirstOrDefaultAsync(r => r.Id == requestId, ct);
        if (request is null)
        {
            return Error.NotFound("Expert review");
        }
        if (!request.IsOpen)
        {
            return Error.Conflict("expert_review_closed", "This review is closed.");
        }

        var message = ExpertRequestMessage.Write(request.Id, tenant.RequiredUserId, MessageSenderRole.Client, body.Body, clock.GetUtcNow());
        db.ExpertRequestMessages.Add(message);
        if (request.AssignedExpertId is { } expertId)
        {
            notifier.ToUser(expertId, NotificationType.ExpertMessage, "New message from the client", new { expertRequestId = request.Id });
        }
        await db.SaveChangesAsync(ct);

        var name = await db.Users.Where(u => u.Id == message.SenderId).Select(u => u.FullName).FirstAsync(ct);
        return new ExpertMessageView(message.Id, message.SenderRole, name, message.Body, message.CreatedAt);
    }

    public async Task<Result> CancelAsync(Guid requestId, CancellationToken ct)
    {
        var request = await db.ExpertRequests.FirstOrDefaultAsync(r => r.Id == requestId, ct);
        if (request is null)
        {
            return Error.NotFound("Expert review");
        }
        if (request.Status is not (ExpertRequestStatus.Open or ExpertRequestStatus.Assigned))
        {
            return Error.Conflict("expert_review_started", "The expert has already started; it can't be cancelled now.");
        }

        request.Cancel(clock.GetUtcNow());
        audit.Add("expert_request.cancelled", "expert_request", request.Id, request.OrgId);
        await db.SaveChangesAsync(ct);
        return Result.Success;
    }

    /// <summary>Shared with the expert and admin panels, which read without the tenant filter.</summary>
    internal static async Task<ExpertReviewResponse> ToResponseAsync(AppDbContext db, ExpertRequest r, CancellationToken ct)
    {
        var messages = await (
                from m in db.ExpertRequestMessages.AsNoTracking()
                join u in db.Users.AsNoTracking() on m.SenderId equals u.Id
                where m.RequestId == r.Id
                orderby m.CreatedAt
                select new ExpertMessageView(m.Id, m.SenderRole, u.FullName, m.Body, m.CreatedAt))
            .ToListAsync(ct);
        var expertName = r.AssignedExpertId is { } id
            ? await db.Users.AsNoTracking().Where(u => u.Id == id).Select(u => u.FullName).FirstOrDefaultAsync(ct)
            : null;

        return new ExpertReviewResponse(r.Id, r.ProjectId, r.ScanId, r.Status, r.Notes, expertName, r.CreatedAt, r.AssignedAt,
            r.StartedAt, r.CompletedAt, r.FinalSummary, r.FinalReportId, messages);
    }
}
