using Penloop.Domain.Authorizations;
using Penloop.Domain.Common;

namespace Penloop.Domain.Scans;

public enum ScanStatus
{
    Queued,
    Running,
    Cancelling,
    Completed,
    Failed,
    Cancelled
}

/// <summary>The stages of a running scan, in the order they happen.</summary>
public enum ScanStage
{
    Recon,
    Enumeration,
    Testing,
    Reporting
}

public enum ScanTrigger
{
    Manual,
    Schedule
}

/// <summary>
/// One run of the methodology against a project. The status only moves along the arrows below;
/// anything else throws, so a buggy worker or a double click can't put a scan in an impossible state.
/// <code>
/// Queued ──claim──► Running (Recon → Enumeration → Testing → Reporting) ──► Completed
///   │                  │  └──► Failed
///   │                  └──cancel──► Cancelling ──► Cancelled
///   └──cancel──► Cancelled            (a Running scan whose worker died goes back to Queued)
/// </code>
/// </summary>
public class Scan : IOrgOwned
{
    public const int FailureReasonMaxLength = 1000;

    private Scan() { }

    public Guid Id { get; private set; }
    public Guid OrgId { get; private set; }
    public Guid ProjectId { get; private set; }
    public Guid AuthorizationId { get; private set; }
    public Guid MethodologyVersionId { get; private set; }
    public TestProfile Profile { get; private set; }
    public ScanTrigger Trigger { get; private set; }
    public Guid? ScheduleId { get; private set; }
    public Guid? RequestedBy { get; private set; }

    public ScanStatus Status { get; private set; }
    public ScanStage? Stage { get; private set; }
    public Guid? WorkerId { get; private set; }

    public DateTimeOffset QueuedAt { get; private set; }
    public DateTimeOffset? StartedAt { get; private set; }
    public DateTimeOffset? FinishedAt { get; private set; }
    public DateTimeOffset? LastProgressAt { get; private set; }
    public string? FailureReason { get; private set; }

    /// <summary>The first completed scan of a project's domain: nothing to compare it with.</summary>
    public bool IsBaseline { get; private set; }

    /// <summary>Counts stored when the scan completes, so the dashboard never has to count findings.</summary>
    public ScanSummary Summary { get; private set; } = ScanSummary.Empty;

    public bool IsActive => Status is ScanStatus.Queued or ScanStatus.Running or ScanStatus.Cancelling;
    public bool IsFinished => Status is ScanStatus.Completed or ScanStatus.Failed or ScanStatus.Cancelled;

    public static Scan Queue(
        ScanAuthorization authorization,
        Guid methodologyVersionId,
        ScanTrigger trigger,
        Guid? requestedBy,
        Guid? scheduleId,
        DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(),
        OrgId = authorization.OrgId,
        ProjectId = authorization.ProjectId,
        AuthorizationId = authorization.Id,
        MethodologyVersionId = methodologyVersionId,
        Profile = authorization.Profile,
        Trigger = trigger,
        RequestedBy = requestedBy,
        ScheduleId = scheduleId,
        Status = ScanStatus.Queued,
        QueuedAt = now
    };

    /// <summary>A scan that took down this many workers is not handed to another one.</summary>
    public const int MaxAttempts = 3;

    /// <summary>How many times a worker has claimed this scan.</summary>
    public int Attempts { get; private set; }

    /// <summary>A worker picked the scan up.</summary>
    public void Claim(Guid workerId, DateTimeOffset now)
    {
        Require(ScanStatus.Queued, "claim");
        Attempts++;
        Status = ScanStatus.Running;
        Stage = ScanStage.Recon;
        WorkerId = workerId;
        StartedAt ??= now;
        LastProgressAt = now;
    }

    /// <summary>Stages only move forward. Reporting the same stage again just refreshes the progress time.</summary>
    public void AdvanceTo(ScanStage stage, DateTimeOffset now)
    {
        Require(ScanStatus.Running, "advance");
        if (stage < Stage)
        {
            throw new DomainRuleException("scan_stage_backwards",
                $"The scan is already in {Stage}; it can't go back to {stage}.");
        }
        Stage = stage;
        LastProgressAt = now;
    }

    public void Complete(ScanSummary summary, bool isBaseline, DateTimeOffset now)
    {
        Require(ScanStatus.Running, "complete");
        Status = ScanStatus.Completed;
        Summary = summary;
        IsBaseline = isBaseline;
        FinishedAt = now;
        LastProgressAt = now;
    }

    public void Fail(string reason, DateTimeOffset now)
    {
        if (IsFinished)
        {
            throw Invalid("fail");
        }
        Status = ScanStatus.Failed;
        FailureReason = Truncate(reason);
        FinishedAt = now;
    }

    /// <summary>
    /// A queued scan stops at once. A running one has to be stopped by its worker first
    /// (a graceful stop, not a kill), so it waits in Cancelling. Returns true when the worker must be told.
    /// </summary>
    public bool RequestCancel(DateTimeOffset now)
    {
        switch (Status)
        {
            case ScanStatus.Queued:
                Status = ScanStatus.Cancelled;
                FinishedAt = now;
                return false;
            case ScanStatus.Running:
                Status = ScanStatus.Cancelling;
                return true;
            case ScanStatus.Cancelling:
                return false; // already asked
            default:
                throw Invalid("cancel");
        }
    }

    /// <summary>The worker stopped. Also used when the worker of a cancelling scan disappears.</summary>
    public void ConfirmCancelled(DateTimeOffset now)
    {
        Require(ScanStatus.Cancelling, "confirm cancel");
        Status = ScanStatus.Cancelled;
        FinishedAt = now;
    }

    /// <summary>
    /// The worker stopped sending heartbeats (or was disabled): put the scan back in the queue for another worker.
    /// After <see cref="MaxAttempts"/> claims the scan itself is the likely cause, so it fails instead of
    /// going round forever. Returns false when it failed.
    /// </summary>
    public bool ReturnToQueue(DateTimeOffset now)
    {
        Require(ScanStatus.Running, "requeue");
        if (Attempts >= MaxAttempts)
        {
            Fail($"Stopped after {Attempts} attempts: every worker that took this scan stopped responding.", now);
            return false;
        }
        Status = ScanStatus.Queued;
        Stage = null;
        WorkerId = null;
        return true;
    }

    /// <summary>An expert added or validated findings after the scan finished.</summary>
    public void UpdateSummary(ScanSummary summary)
    {
        Require(ScanStatus.Completed, "update summary");
        Summary = summary;
    }

    private void Require(ScanStatus expected, string action)
    {
        if (Status != expected)
        {
            throw Invalid(action);
        }
    }

    private DomainRuleException Invalid(string action) =>
        new("scan_invalid_transition", $"Can't {action} a scan that is {Status}.");

    private static string Truncate(string reason)
    {
        var value = string.IsNullOrWhiteSpace(reason) ? "No reason given." : reason.Trim();
        return value.Length > FailureReasonMaxLength ? value[..FailureReasonMaxLength] : value;
    }
}
