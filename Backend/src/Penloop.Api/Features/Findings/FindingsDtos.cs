using Penloop.Domain.Enums;

namespace Penloop.Api.Features.Findings;

public sealed record FindingSummary(
    Guid Id, string Title, Severity Severity, FindingLifecycleState LifecycleState, string AffectedAsset, string ImpactSummary,
    int FirstSeenCycle, bool RetestRequested);

public sealed record FindingHistoryItem(Guid ScanId, int CycleNumber, FindingLifecycleState LifecycleState, DateTime? CompletedAt);

public sealed record FindingDetails(
    Guid Id, Guid WebsiteId, string Domain, Guid ScanId, int CycleNumber, string Title, Severity Severity, FindingLifecycleState LifecycleState,
    string AffectedAsset, string? EvidencePayload, string ImpactSummary, string SuggestedFix, bool RetestRequested, int FirstSeenCycle,
    DateTime CreatedAt, IReadOnlyList<FindingHistoryItem> History);

/// <summary>The scan that will show if the problem is gone.</summary>
public sealed record RetestResponse(Guid FindingId, Guid ScanId, int CycleNumber);

public sealed record CompareCycle(Guid ScanId, int CycleNumber, DateTime? CompletedAt, int OpenFindings);

/// <param name="Baseline">Null for the first cycle: then everything is new.</param>
public sealed record CompareResponse(
    CompareCycle? Baseline, CompareCycle Current,
    IReadOnlyList<FindingSummary> Regression, IReadOnlyList<FindingSummary> New,
    IReadOnlyList<FindingSummary> StillOpen, IReadOnlyList<FindingSummary> VerifiedClean);
