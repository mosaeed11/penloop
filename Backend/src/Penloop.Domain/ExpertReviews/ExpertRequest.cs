using Penloop.Domain.Common;

namespace Penloop.Domain.ExpertReviews;

/// <summary>
/// Open → Assigned (admin picks an expert) → InReview (expert opens the package) → Completed.
/// The client can cancel while nobody is working on it yet.
/// While a request is not finished, its scan shows as waiting_for_human_review.
/// </summary>
public enum ExpertRequestStatus
{
    Open,
    Assigned,
    InReview,
    Completed,
    Cancelled
}

/// <summary>A client asking a human expert to review a finished scan.</summary>
public class ExpertRequest : IOrgOwned
{
    public const int NotesMaxLength = 4000;

    private ExpertRequest() { }

    public Guid Id { get; private set; }
    public Guid OrgId { get; private set; }
    public Guid ProjectId { get; private set; }
    public Guid ScanId { get; private set; }
    public ExpertRequestStatus Status { get; private set; }
    public string? Notes { get; private set; }
    public Guid RequestedBy { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? AssignedExpertId { get; private set; }
    public DateTimeOffset? AssignedAt { get; private set; }
    public DateTimeOffset? StartedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }

    /// <summary>The expert's executive summary for the final report.</summary>
    public string? FinalSummary { get; private set; }

    public Guid? FinalReportId { get; private set; }

    /// <summary>
    /// Snapshot of what the expert gets: authorization, scope, rules of engagement and the
    /// automated findings at the moment of the request. JSON, evidence already masked.
    /// </summary>
    public string AssessmentPackageJson { get; private set; } = null!;

    public bool IsOpen => Status is ExpertRequestStatus.Open or ExpertRequestStatus.Assigned or ExpertRequestStatus.InReview;

    public static ExpertRequest Create(
        Guid orgId, Guid projectId, Guid scanId, string? notes, string assessmentPackageJson, Guid requestedBy, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(),
        OrgId = orgId,
        ProjectId = projectId,
        ScanId = scanId,
        Status = ExpertRequestStatus.Open,
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        AssessmentPackageJson = assessmentPackageJson,
        RequestedBy = requestedBy,
        CreatedAt = now
    };

    /// <summary>The admin can assign again (hand it to someone else) until the review starts.</summary>
    public void Assign(Guid expertId, DateTimeOffset now)
    {
        if (Status is not (ExpertRequestStatus.Open or ExpertRequestStatus.Assigned))
        {
            throw Invalid("assign");
        }
        AssignedExpertId = expertId;
        AssignedAt = now;
        Status = ExpertRequestStatus.Assigned;
    }

    /// <summary>Called when the expert opens the package. Opening it again changes nothing.</summary>
    public void StartReview(DateTimeOffset now)
    {
        if (Status == ExpertRequestStatus.Assigned)
        {
            Status = ExpertRequestStatus.InReview;
            StartedAt = now;
        }
    }

    public void Complete(string summary, Guid reportId, DateTimeOffset now)
    {
        if (Status != ExpertRequestStatus.InReview)
        {
            throw Invalid("complete");
        }
        ArgumentException.ThrowIfNullOrWhiteSpace(summary);
        FinalSummary = summary.Trim();
        FinalReportId = reportId;
        CompletedAt = now;
        Status = ExpertRequestStatus.Completed;
    }

    public void Cancel(DateTimeOffset now)
    {
        if (Status is not (ExpertRequestStatus.Open or ExpertRequestStatus.Assigned))
        {
            throw Invalid("cancel");
        }
        Status = ExpertRequestStatus.Cancelled;
        CompletedAt = now;
    }

    private DomainRuleException Invalid(string action) =>
        new("expert_request_invalid_transition", $"Can't {action} a request that is {Status}.");
}
