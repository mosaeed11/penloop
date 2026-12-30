using Penloop.Domain.Enums;

namespace Penloop.Domain.Entities;

public class SecurityScan
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WebsiteId { get; set; }

    /// <summary>1, 2, 3... per website.</summary>
    public int CycleNumber { get; set; }

    public ScanCadence Cadence { get; set; } = ScanCadence.OneTime;
    public ScanStatus Status { get; set; } = ScanStatus.Queued;
    public int ProgressPct { get; set; }
    public string? FailureReason { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime CreatedAt { get; set; }

    public Website? Website { get; set; }
    public List<Finding> Findings { get; set; } = [];
}
