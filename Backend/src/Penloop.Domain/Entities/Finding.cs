using Penloop.Domain.Enums;

namespace Penloop.Domain.Entities;

/// <summary>
/// One finding as one scan saw it. The same problem gets a new row in every cycle, which is how its
/// history is kept; the rows of one problem share the same website, title and affected asset.
/// </summary>
public class Finding
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WebsiteId { get; set; }
    public Guid ScanId { get; set; }
    public required string Title { get; set; }
    public Severity Severity { get; set; }
    public FindingLifecycleState LifecycleState { get; set; } = FindingLifecycleState.New;
    public required string AffectedAsset { get; set; }
    public string? EvidencePayload { get; set; }
    public required string ImpactSummary { get; set; }
    public required string SuggestedFix { get; set; }
    public bool RetestRequested { get; set; }
    public int FirstSeenCycle { get; set; }
    public DateTime CreatedAt { get; set; }

    public SecurityScan? Scan { get; set; }
    public Website? Website { get; set; }

    public bool IsOpen => LifecycleState != FindingLifecycleState.VerifiedClean;

    public (string, string) Key => (Title, AffectedAsset);
}
