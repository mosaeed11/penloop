using Penloop.Domain.Common;

namespace Penloop.Domain.Findings;

/// <summary>
/// A vulnerability over time: one row per fingerprint per project, however many scans found it.
/// What a particular scan saw is in <see cref="ScanFinding"/>.
/// </summary>
public class Finding : IOrgOwned
{
    public const int FalsePositiveReasonMaxLength = 1000;

    private Finding() { }

    public Guid Id { get; private set; }
    public Guid OrgId { get; private set; }
    public Guid ProjectId { get; private set; }
    public string Fingerprint { get; private set; } = null!;
    public string TestId { get; private set; } = null!;
    public string Category { get; private set; } = null!;
    public string Asset { get; private set; } = null!;
    public string Endpoint { get; private set; } = null!;
    public string? Parameter { get; private set; }

    public Guid FirstSeenScanId { get; private set; }
    public Guid LastSeenScanId { get; private set; }
    public DateTimeOffset FirstSeenAt { get; private set; }
    public DateTimeOffset LastSeenAt { get; private set; }

    public bool IsFalsePositive { get; private set; }
    public string? FalsePositiveReason { get; private set; }
    public Guid? FalsePositiveMarkedBy { get; private set; }
    public DateTimeOffset? FalsePositiveMarkedAt { get; private set; }

    public static Finding Discover(
        Guid orgId, Guid projectId, string testId, string category,
        string asset, string endpoint, string? parameter, Guid scanId, DateTimeOffset now)
    {
        var normalizedEndpoint = FindingFingerprint.NormalizeEndpoint(endpoint);
        return new Finding
        {
            Id = Guid.CreateVersion7(),
            OrgId = orgId,
            ProjectId = projectId,
            Fingerprint = FindingFingerprint.Compute(asset, endpoint, parameter, testId),
            TestId = testId.Trim().ToUpperInvariant(),
            Category = category.Trim(),
            Asset = asset.Trim().ToLowerInvariant(),
            Endpoint = normalizedEndpoint,
            Parameter = string.IsNullOrWhiteSpace(parameter) ? null : parameter.Trim(),
            FirstSeenScanId = scanId,
            LastSeenScanId = scanId,
            FirstSeenAt = now,
            LastSeenAt = now
        };
    }

    public void SeenIn(Guid scanId, DateTimeOffset now)
    {
        LastSeenScanId = scanId;
        LastSeenAt = now;
    }

    public void MarkFalsePositive(string reason, Guid markedBy, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        IsFalsePositive = true;
        FalsePositiveReason = reason.Trim();
        FalsePositiveMarkedBy = markedBy;
        FalsePositiveMarkedAt = now;
    }

    /// <summary>Returns true when the finding had been marked false positive, i.e. it is being reopened.</summary>
    public bool ClearFalsePositive()
    {
        var was = IsFalsePositive;
        IsFalsePositive = false;
        FalsePositiveReason = null;
        FalsePositiveMarkedBy = null;
        FalsePositiveMarkedAt = null;
        return was;
    }
}
