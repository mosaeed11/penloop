using Penloop.Api.Features.Websites;
using Penloop.Domain.Enums;

namespace Penloop.Api.Features.Scans;

/// <param name="Cadence">"weekly" and "monthly" start a scan now and repeat it. "one_time" leaves an existing schedule as it is.</param>
public sealed record StartScanRequest(ScanCadence Cadence = ScanCadence.OneTime);

public sealed record LifecycleCounts(int New, int StillOpen, int Regression, int VerifiedClean);

/// <param name="OpenFindings">Null until the scan is completed.</param>
public sealed record ScanResponse(
    Guid Id, Guid WebsiteId, string Domain, int CycleNumber, ScanCadence Cadence, ScanStatus Status, int ProgressPct, string? FailureReason,
    DateTime CreatedAt, DateTime? StartedAt, DateTime? CompletedAt, SeverityCounts? OpenFindings, LifecycleCounts? Changes);
