using DnC.Application.Common;
using DnC.Domain.Findings;
using DnC.Domain.Reports;
using FluentValidation;
using Severity = DnC.Domain.Findings.Severity;

namespace DnC.Application.Findings;

/// <summary>Filters for the findings table. Several values per filter: ?severity=high&amp;severity=critical.</summary>
public sealed record FindingQuery(string[]? Severity, string[]? Status, string? Endpoint, bool? IncludeFalsePositives, int? Page, int? PageSize);

public sealed record FindingListItem(
    Guid Id,
    Guid FindingId,
    string Title,
    Severity Severity,
    FindingStatus? Status,
    string TestId,
    string Category,
    string Asset,
    string Endpoint,
    string? Parameter,
    FindingSource Source,
    ValidationStatus ValidationStatus,
    bool IsFalsePositive,
    bool NotRetested);

public sealed record EvidenceView(string? Request, string? Response, string? Payload, string? Notes, IReadOnlyList<string>? ScreenshotUrls);

public sealed record FindingDetails(
    Guid Id,
    Guid FindingId,
    Guid ScanId,
    Guid ProjectId,
    string Title,
    Severity Severity,
    FindingStatus? Status,
    string TestId,
    string Category,
    string? OwaspMapping,
    string Asset,
    string Endpoint,
    string? Parameter,
    string? HttpMethod,
    string? Description,
    string? Impact,
    string? Remediation,
    EvidenceView? Evidence,
    FindingSource Source,
    ValidationStatus ValidationStatus,
    string? ValidationNote,
    bool IsFalsePositive,
    string? FalsePositiveReason,
    DateTimeOffset FirstSeenAt,
    DateTimeOffset LastSeenAt,
    bool NotRetested);

/// <summary>Only the false-positive flag can change here (spec, Phase 6). Reason is required when setting it.</summary>
public sealed record UpdateFindingRequest(bool IsFalsePositive, string? Reason);

public sealed record FindingHistoryEntry(Guid ScanId, DateTimeOffset At, FindingStatus? Status, Severity Severity, ValidationStatus ValidationStatus);

public sealed record FindingHistory(
    Guid FindingId,
    DateTimeOffset FirstSeenAt,
    DateTimeOffset LastSeenAt,
    bool IsFalsePositive,
    string? FalsePositiveReason,
    DateTimeOffset? FalsePositiveMarkedAt,
    IReadOnlyList<FindingHistoryEntry> Scans);

public sealed record CompareResponse(
    Guid OlderScanId,
    Guid NewerScanId,
    DateTimeOffset? OlderFinishedAt,
    DateTimeOffset? NewerFinishedAt,
    IReadOnlyList<FindingListItem> New,
    IReadOnlyList<FindingListItem> Fixed,
    IReadOnlyList<FindingListItem> Persistent,
    IReadOnlyList<FindingListItem> Reopened,
    IReadOnlyList<FindingListItem> Regression);

public interface IFindingService
{
    Task<Result<PagedResult<FindingListItem>>> ListForScanAsync(Guid scanId, FindingQuery query, CancellationToken ct);
    Task<Result<FindingDetails>> GetAsync(Guid scanFindingId, CancellationToken ct);
    Task<Result<FindingDetails>> UpdateAsync(Guid scanFindingId, UpdateFindingRequest request, CancellationToken ct);
    Task<Result<FindingHistory>> HistoryAsync(Guid scanFindingId, CancellationToken ct);
    Task<Result<CompareResponse>> CompareAsync(Guid projectId, Guid scan1, Guid scan2, CancellationToken ct);
}

// ---- Reports ----

public sealed record ReportStatusResponse(Guid Id, Guid ScanId, ReportKind Kind, ReportStatus Status, DateTimeOffset RequestedAt, DateTimeOffset? GeneratedAt, long? SizeBytes, string? FailureReason);

public sealed record ReportFile(Stream Content, string FileName);

public interface IReportService
{
    Task<Result<ReportStatusResponse>> RequestAsync(Guid scanId, CancellationToken ct);

    /// <summary>The file when it is ready; otherwise the status, so the client can show "still preparing".</summary>
    Task<Result<(ReportStatusResponse Status, ReportFile? File)>> DownloadAsync(Guid scanId, CancellationToken ct);
}

public sealed class UpdateFindingRequestValidator : AbstractValidator<UpdateFindingRequest>
{
    public UpdateFindingRequestValidator() =>
        RuleFor(x => x.Reason)
            .NotEmpty().When(x => x.IsFalsePositive).WithMessage("Say why this is a false positive.")
            .MaximumLength(Finding.FalsePositiveReasonMaxLength);
}
