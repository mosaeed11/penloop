using Microsoft.EntityFrameworkCore;
using Penloop.Api.Common;
using Penloop.Api.Features.ExpertReview;
using Penloop.Api.Features.Notifications;
using Penloop.Api.Features.Reports;
using Penloop.Api.Features.Scans;
using Penloop.Domain.ExpertReviews;
using Penloop.Domain.Findings;
using Penloop.Domain.Notifications;
using Penloop.Domain.Reports;
using Penloop.Domain.Scans;
using Penloop.Infrastructure.Audit;
using Penloop.Infrastructure.Common;
using Penloop.Infrastructure.Jobs;
using Penloop.Infrastructure.Persistence;

namespace Penloop.Api.Features.ExpertPanel;

/// <summary>
/// The expert's side of a review. An expert sees only the requests assigned to them; any other id
/// is "not found", the same as a missing one. Changes need the review to be open (InReview),
/// which happens the first time the expert opens it.
/// </summary>
public sealed class ExpertPanelService(
    AppDbContext db,
    ICurrentUser current,
    AuditTrail audit,
    UserNotifier notifier,
    ScanResults results,
    IJobQueue jobs,
    TimeProvider clock) : IExpertPanelService
{
    private Guid ExpertId => current.UserId ?? throw new InvalidOperationException("No signed-in user.");

    private IQueryable<ExpertRequest> Mine => db.ExpertRequests.IgnoreQueryFilters().Where(r => r.AssignedExpertId == ExpertId);

    public async Task<IReadOnlyList<ExpertRequestItem>> RequestsAsync(ExpertRequestStatus? status, CancellationToken ct)
    {
        var requests = Mine.AsNoTracking();
        if (status is { } s) requests = requests.Where(r => r.Status == s);

        return await (
                from r in requests
                join o in db.Organizations on r.OrgId equals o.Id
                join p in db.Projects.IgnoreQueryFilters() on r.ProjectId equals p.Id
                join d in db.Domains.IgnoreQueryFilters() on r.ProjectId equals d.ProjectId
                orderby r.AssignedAt descending
                select new ExpertRequestItem(r.Id, o.Name, p.Name, d.Hostname, r.Status, r.AssignedAt!.Value, r.StartedAt, r.CompletedAt))
            .ToListAsync(ct);
    }

    public async Task<Result<ExpertWorkspace>> OpenAsync(Guid requestId, CancellationToken ct)
    {
        var request = await Mine.FirstOrDefaultAsync(r => r.Id == requestId, ct);
        if (request is null)
        {
            return Error.NotFound("Expert request");
        }
        if (request.Status == ExpertRequestStatus.Cancelled)
        {
            // the client withdrew it: the package (scope, findings) is no longer the expert's to read
            return Error.Conflict("expert_request_cancelled", "The client cancelled this request.");
        }

        // Opening the package is recorded every time: it holds the client's scope and findings.
        request.StartReview(clock.GetUtcNow());
        audit.Add("expert_request.opened", "expert_request", request.Id, request.OrgId);
        await db.SaveChangesAsync(ct);

        return new ExpertWorkspace(
            await ExpertReviewService.ToResponseAsync(db, request, ct),
            request.AssessmentPackageJson,
            await FindingsQuery(request.ScanId).ToListAsync(ct));
    }

    public async Task<Result<ExpertFindingView>> ValidateAsync(Guid requestId, ValidateFindingRequest body, CancellationToken ct)
    {
        var request = await Mine.AsNoTracking().FirstOrDefaultAsync(r => r.Id == requestId, ct);
        if (request is null)
        {
            return Error.NotFound("Expert request");
        }
        if (request.Status != ExpertRequestStatus.InReview)
        {
            return Error.Conflict("review_not_in_progress", "Open the request to start the review first.");
        }

        var row = await db.ScanFindings.IgnoreQueryFilters().FirstOrDefaultAsync(f => f.Id == body.FindingId && f.ScanId == request.ScanId, ct);
        if (row is null)
        {
            // not a finding of this request's scan
            return Error.NotFound("Finding");
        }

        var now = clock.GetUtcNow();
        row.Validate(body.Decision, body.Note, ExpertId, now);

        // The client had dismissed it as a false positive, and the expert says it is real: it is back.
        var finding = await db.Findings.IgnoreQueryFilters().FirstAsync(f => f.Id == row.FindingId, ct);
        var reopened = body.Decision == ValidationStatus.Confirmed && finding.ClearFalsePositive();
        if (reopened)
        {
            row.SetStatus(FindingStatus.Reopened);
        }
        else if (body.Decision == ValidationStatus.FalsePositive)
        {
            // The verdict is about the vulnerability, so it goes on the finding: later scans leave it out too.
            finding.MarkFalsePositive(body.Note!, ExpertId, now);
        }

        await results.RecountScansWithAsync(finding.Id, ct);
        audit.Add("finding.validated", "scan_finding", row.Id, row.OrgId,
            new { decision = body.Decision.ToString(), reopened, expertRequestId = request.Id });
        await db.SaveChangesAsync(ct);

        return (await FindingsQuery(row.ScanId, row.Id).ToListAsync(ct)).Single();
    }

    /// <summary>
    /// The only way to close a finding no scan can retest (one an expert found by hand, a page that is gone, or a
    /// host that left the scope). Same rules as a verdict: the assigned expert, while the review is open.
    /// </summary>
    public async Task<Result> MarkFixedAsync(Guid requestId, MarkFindingFixedRequest body, CancellationToken ct)
    {
        var request = await Mine.AsNoTracking().FirstOrDefaultAsync(r => r.Id == requestId, ct);
        if (request is null)
        {
            return Error.NotFound("Expert request");
        }
        if (request.Status != ExpertRequestStatus.InReview)
        {
            return Error.Conflict("review_not_in_progress", "Open the request to start the review first.");
        }

        var row = await db.ScanFindings.IgnoreQueryFilters().FirstOrDefaultAsync(f => f.Id == body.FindingId && f.ScanId == request.ScanId, ct);
        if (row is null)
        {
            return Error.NotFound("Finding");
        }

        // Scans that finished after the reviewed one may list it too.
        var reviewed = await db.Scans.IgnoreQueryFilters().AsNoTracking().FirstAsync(s => s.Id == request.ScanId, ct);
        var later = await (
                from f in db.ScanFindings.IgnoreQueryFilters()
                join s in db.Scans.IgnoreQueryFilters() on f.ScanId equals s.Id
                where f.FindingId == row.FindingId && s.Status == ScanStatus.Completed && s.FinishedAt > reviewed.FinishedAt
                      && f.Status != FindingStatus.Fixed
                select f)
            .ToListAsync(ct);
        if (later.Any(f => !f.NotRetested))
        {
            return Error.Conflict("finding_seen_later", "A later scan found this again, so it can't be marked fixed here.");
        }

        var now = clock.GetUtcNow();
        row.MarkFixed(body.Note, ExpertId, now);
        foreach (var carried in later)
        {
            carried.MarkFixed(body.Note, ExpertId, now);
        }

        await results.RecountScansWithAsync(row.FindingId, ct);
        audit.Add("finding.marked_fixed", "scan_finding", row.Id, row.OrgId,
            new { findingId = row.FindingId, note = body.Note.Trim(), carriedRows = later.Count, expertRequestId = request.Id });
        await db.SaveChangesAsync(ct);
        return Result.Success;
    }

    public async Task<Result<ExpertFindingView>> AddFindingAsync(Guid requestId, ManualFindingRequest body, CancellationToken ct)
    {
        var request = await Mine.AsNoTracking().FirstOrDefaultAsync(r => r.Id == requestId, ct);
        if (request is null)
        {
            return Error.NotFound("Expert request");
        }
        if (request.Status != ExpertRequestStatus.InReview)
        {
            return Error.Conflict("expert_review_not_in_progress", "Open the review before adding findings.");
        }

        var now = clock.GetUtcNow();
        var scan = await db.Scans.IgnoreQueryFilters().FirstAsync(s => s.Id == request.ScanId, ct);
        var authorization = await db.ScanAuthorizations.IgnoreQueryFilters().AsNoTracking().FirstAsync(a => a.Id == scan.AuthorizationId, ct);
        if (!authorization.IsActive(now))
        {
            return Error.Forbidden("authorization_expired", "The client's authorization is no longer active; no new testing results can be added.");
        }

        var testId = body.TestId.Trim().ToUpperInvariant();
        var category = await db.MethodologyTests.AsNoTracking()
            .Where(t => t.VersionId == scan.MethodologyVersionId && t.TestId == testId)
            .Select(t => t.Category)
            .FirstOrDefaultAsync(ct) ?? "Manual";

        var fingerprint = FindingFingerprint.Compute(authorization.Hostname, body.Endpoint, body.Parameter, testId);
        var finding = await db.Findings.IgnoreQueryFilters().FirstOrDefaultAsync(f => f.ProjectId == scan.ProjectId && f.Fingerprint == fingerprint, ct);
        var known = finding is not null;
        if (finding is null)
        {
            finding = Finding.Discover(scan.OrgId, scan.ProjectId, testId, category, authorization.Hostname, body.Endpoint, body.Parameter, scan.Id, now);
            db.Findings.Add(finding);
        }
        else if (await db.ScanFindings.IgnoreQueryFilters().AnyAsync(f => f.ScanId == scan.Id && f.FindingId == finding.Id, ct))
        {
            return Error.Conflict("finding_already_reported", "This scan already has that finding. Validate it instead.");
        }

        var evidence = body.EvidenceRequest is null && body.EvidenceResponse is null
            ? null
            : new Evidence(body.EvidenceRequest, body.EvidenceResponse, null, null, null);
        var row = ScanFinding.Detected(finding, scan.Id, body.Severity, body.Title, body.Description, body.Impact, body.Remediation,
            body.HttpMethod, evidence, FindingSource.Manual, ExpertId, now);
        // known before: still open the last time it was listed, or fixed and now back
        var lastStatus = !known ? null : await (
                from f in db.ScanFindings.IgnoreQueryFilters()
                join s in db.Scans.IgnoreQueryFilters() on f.ScanId equals s.Id
                where f.FindingId == finding.Id && s.Status == ScanStatus.Completed && s.FinishedAt < scan.FinishedAt
                orderby s.FinishedAt descending
                select f.Status)
            .FirstOrDefaultAsync(ct);
        row.SetStatus(!known ? FindingStatus.New : lastStatus == FindingStatus.Fixed ? FindingStatus.Regression : FindingStatus.Persistent);
        row.Validate(ValidationStatus.Confirmed, null, ExpertId, now); // the expert found it by hand
        db.ScanFindings.Add(row);

        await results.RecountAsync(scan, ct);
        audit.Add("finding.added_manually", "scan_finding", row.Id, row.OrgId, new { expertRequestId = request.Id, testId, severity = body.Severity.ToString() });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsDuplicateKey())
        {
            return Error.Conflict("finding_already_reported", "This scan already has that finding. Validate it instead.");
        }

        return (await FindingsQuery(scan.Id, row.Id).ToListAsync(ct)).Single();
    }

    public async Task<Result<ExpertMessageView>> SendMessageAsync(Guid requestId, ExpertMessageRequest body, CancellationToken ct)
    {
        var request = await Mine.AsNoTracking().FirstOrDefaultAsync(r => r.Id == requestId, ct);
        if (request is null)
        {
            return Error.NotFound("Expert request");
        }
        if (!request.IsOpen)
        {
            return Error.Conflict("expert_review_closed", "This review is closed.");
        }

        var message = ExpertRequestMessage.Write(request.Id, ExpertId, MessageSenderRole.Expert, body.Body, clock.GetUtcNow());
        db.ExpertRequestMessages.Add(message);
        notifier.ToUser(request.RequestedBy, NotificationType.ExpertMessage, "New message from your expert", new { expertRequestId = request.Id });
        await db.SaveChangesAsync(ct);

        var name = await db.Users.Where(u => u.Id == ExpertId).Select(u => u.FullName).FirstAsync(ct);
        return new ExpertMessageView(message.Id, message.SenderRole, name, message.Body, message.CreatedAt);
    }

    public async Task<Result<ExpertReviewResponse>> CompleteAsync(Guid requestId, CompleteReviewRequest body, CancellationToken ct)
    {
        var request = await Mine.FirstOrDefaultAsync(r => r.Id == requestId, ct);
        if (request is null)
        {
            return Error.NotFound("Expert request");
        }
        if (request.Status != ExpertRequestStatus.InReview)
        {
            return Error.Conflict("expert_review_not_in_progress", "Only a review in progress can be completed.");
        }

        // The final report is the expert's word on every automated finding, so none may be left open.
        var pending = await db.ScanFindings.IgnoreQueryFilters().CountAsync(f =>
            f.ScanId == request.ScanId && f.Status != FindingStatus.Fixed && f.ValidationStatus == ValidationStatus.Pending, ct);
        if (pending > 0)
        {
            return Error.Conflict("findings_not_validated", $"{pending} finding(s) still need a decision (confirmed or false positive).");
        }

        var now = clock.GetUtcNow();
        var report = Report.Request(request.OrgId, request.ScanId, ReportKind.ExpertReview, request.Id, ExpertId, now);
        db.Reports.Add(report);
        request.Complete(body.Summary, report.Id, now);
        audit.Add("expert_request.completed", "expert_request", request.Id, request.OrgId, new { reportId = report.Id });
        await db.SaveChangesAsync(ct);

        // the organization is told when the PDF is ready (ReportNotifications)
        var reportId = report.Id;
        jobs.Enqueue<ReportGenerator>(g => g.GenerateAsync(reportId, CancellationToken.None));

        return await ExpertReviewService.ToResponseAsync(db, request, ct);
    }

    /// <summary>Filters come before the projection: EF can't translate a filter on a constructed record.</summary>
    private IQueryable<ExpertFindingView> FindingsQuery(Guid scanId, Guid? only = null) =>
        from sf in db.ScanFindings.IgnoreQueryFilters().AsNoTracking()
        join f in db.Findings.IgnoreQueryFilters().AsNoTracking() on sf.FindingId equals f.Id
        where sf.ScanId == scanId && sf.Status != FindingStatus.Fixed && (only == null || sf.Id == only)
        orderby (sf.Severity == Severity.Critical ? 4 : sf.Severity == Severity.High ? 3 : sf.Severity == Severity.Medium ? 2 : sf.Severity == Severity.Low ? 1 : 0) descending, sf.Title
        select new ExpertFindingView(sf.Id, f.Id, f.TestId, sf.Title, sf.Severity, sf.Status, f.Asset, f.Endpoint, f.Parameter,
            sf.Description, sf.Impact, sf.Remediation, sf.Evidence == null ? null : sf.Evidence.Request, sf.Evidence == null ? null : sf.Evidence.Response, sf.Source,
            sf.ValidationStatus, sf.ValidationNote, f.IsFalsePositive, f.FalsePositiveReason, sf.NotRetested);
}
