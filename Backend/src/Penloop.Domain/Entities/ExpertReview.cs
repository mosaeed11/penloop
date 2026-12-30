using Penloop.Domain.Enums;

namespace Penloop.Domain.Entities;

public class ExpertReview
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ScanId { get; set; }

    /// <summary>Null when the member who asked has left the organization.</summary>
    public Guid? RequestedBy { get; set; }

    public required string Brief { get; set; }
    public ExpertReviewStatus Status { get; set; } = ExpertReviewStatus.Submitted;
    public string? FinalNotes { get; set; }
    public DateTime CreatedAt { get; set; }

    public SecurityScan? Scan { get; set; }
    public User? RequestedByUser { get; set; }
}
