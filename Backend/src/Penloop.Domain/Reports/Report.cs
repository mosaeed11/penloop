using Penloop.Domain.Common;

namespace Penloop.Domain.Reports;

public enum ReportStatus
{
    Pending,
    Ready,
    Failed
}

public enum ReportKind
{
    /// <summary>Built from the automated scan.</summary>
    Automated,

    /// <summary>The final report an expert submits: automated + validated + manual findings.</summary>
    ExpertReview
}

/// <summary>
/// A PDF report. It is built in the background (a Hangfire job), never inside the HTTP request,
/// so the client asks for it, gets "pending", and downloads it when it is ready.
/// </summary>
public class Report : IOrgOwned
{
    private Report() { }

    public Guid Id { get; private set; }
    public Guid OrgId { get; private set; }
    public Guid ScanId { get; private set; }
    public ReportKind Kind { get; private set; }
    public Guid? ExpertRequestId { get; private set; }
    public ReportStatus Status { get; private set; }
    public Guid? GeneratedBy { get; private set; }
    public DateTimeOffset RequestedAt { get; private set; }
    public DateTimeOffset? GeneratedAt { get; private set; }

    /// <summary>Relative to the reports folder, never a full path from the client.</summary>
    public string? FilePath { get; private set; }

    public long? SizeBytes { get; private set; }
    public string? FailureReason { get; private set; }

    public static Report Request(Guid orgId, Guid scanId, ReportKind kind, Guid? expertRequestId, Guid? requestedBy, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(),
        OrgId = orgId,
        ScanId = scanId,
        Kind = kind,
        ExpertRequestId = expertRequestId,
        Status = ReportStatus.Pending,
        GeneratedBy = requestedBy,
        RequestedAt = now
    };

    public void MarkReady(string filePath, long sizeBytes, DateTimeOffset now)
    {
        Status = ReportStatus.Ready;
        FilePath = filePath;
        SizeBytes = sizeBytes;
        GeneratedAt = now;
        FailureReason = null;
    }

    public void MarkFailed(string reason, DateTimeOffset now)
    {
        Status = ReportStatus.Failed;
        FailureReason = reason.Length > 1000 ? reason[..1000] : reason;
        GeneratedAt = now;
    }

    /// <summary>
    /// Pending for longer than this means the build job was lost (for example the server stopped between
    /// saving the report and queueing its job). Asking again then starts a new build.
    /// </summary>
    public static readonly TimeSpan StuckAfter = TimeSpan.FromMinutes(15);

    public bool IsBeingBuilt(DateTimeOffset now) => Status == ReportStatus.Pending && now - RequestedAt < StuckAfter;

    /// <summary>Generate again, for example after a failure or after an expert changed the findings.</summary>
    public void Regenerate(Guid? requestedBy, DateTimeOffset now)
    {
        Status = ReportStatus.Pending;
        GeneratedBy = requestedBy;
        RequestedAt = now;
        FailureReason = null;
    }
}
