using Penloop.Domain.Authorizations;
using Penloop.Domain.Findings;
using Penloop.Domain.Methodology;
using Penloop.Domain.Scans;
using Penloop.Infrastructure.Common;

namespace Penloop.Api.Features.Scans;

public sealed record ScanResponse(
    Guid Id,
    Guid ProjectId,
    ScanStatus Status,
    ScanStage? Stage,
    int ProgressPercent,
    TestProfile Profile,
    ScanTrigger Trigger,
    string MethodologyVersion,
    bool IsBaseline,
    bool WaitingForHumanReview,
    DateTimeOffset QueuedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt,
    string? FailureReason,
    ScanSummary Summary);

/// <summary>From and To are about when the scan was asked for. From is included, To is not.</summary>
public sealed record ScanHistoryQuery(ScanStatus? Status, DateTimeOffset? From, DateTimeOffset? To, int? Page, int? PageSize);

public sealed record ScanListItem(
    Guid Id,
    ScanStatus Status,
    ScanStage? Stage,
    ScanTrigger Trigger,
    bool IsBaseline,
    DateTimeOffset QueuedAt,
    DateTimeOffset? FinishedAt,
    ScanSummary Summary);

public sealed record FindingBrief(Guid Id, Guid FindingId, string Title, Severity Severity, string Asset, string Endpoint, FindingStatus? Status);

/// <summary>The result page of one scan: counts, and what changed since the previous completed scan.</summary>
public sealed record ScanResultResponse(
    Guid ScanId,
    ScanStatus Status,
    bool IsBaseline,
    Guid? PreviousScanId,
    ScanSummary Summary,
    int Persistent,
    IReadOnlyList<FindingBrief> NewFindings,
    IReadOnlyList<FindingBrief> FixedFindings,
    IReadOnlyList<FindingBrief> Regressions);

public interface IScanService
{
    Task<Result<ScanResponse>> StartAsync(Guid projectId, CancellationToken ct);
    Task<Result<ScanResponse>> GetAsync(Guid scanId, CancellationToken ct);
    Task<Result<ScanResponse>> CancelAsync(Guid scanId, CancellationToken ct);
    Task<Result<PagedResult<ScanListItem>>> ListForProjectAsync(Guid projectId, ScanHistoryQuery query, CancellationToken ct);
    Task<Result<ScanResultResponse>> GetResultAsync(Guid scanId, CancellationToken ct);
}

/// <summary>Pushes scan changes to the browsers watching them (SignalR in the API).</summary>
public interface IScanNotifier
{
    Task ScanChangedAsync(Guid orgId, Guid projectId, Guid scanId, ScanStatus status, ScanStage? stage, CancellationToken ct);
}

/// <summary>Things that happen when a scan finishes: notifications, emails, reports. Filled by later features.</summary>
public interface IScanFinishedHandler
{
    Task OnScanFinishedAsync(Guid scanId, CancellationToken ct);
}

public static class ScanProgress
{
    /// <summary>A rough percentage for the progress bar, from the stage. Workers don't report finer progress.</summary>
    public static int Percent(ScanStatus status, ScanStage? stage) => status switch
    {
        ScanStatus.Completed => 100,
        ScanStatus.Queued => 0,
        _ when stage is null => 0,
        _ => stage switch
        {
            ScanStage.Recon => 10,
            ScanStage.Enumeration => 30,
            ScanStage.Testing => 60,
            ScanStage.Reporting => 90,
            _ => 0
        }
    };
}
