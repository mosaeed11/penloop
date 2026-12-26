using Penloop.Domain.Reports;
using Penloop.Infrastructure.Common;

namespace Penloop.Api.Features.Reports;

public sealed record ReportStatusResponse(Guid Id, Guid ScanId, ReportKind Kind, ReportStatus Status, DateTimeOffset RequestedAt, DateTimeOffset? GeneratedAt, long? SizeBytes, string? FailureReason);

public sealed record ReportFile(Stream Content, string FileName);

public interface IReportService
{
    Task<Result<ReportStatusResponse>> RequestAsync(Guid scanId, CancellationToken ct);

    /// <summary>The file when it is ready; otherwise the status, so the client can show "still preparing".</summary>
    Task<Result<(ReportStatusResponse Status, ReportFile? File)>> DownloadAsync(Guid scanId, CancellationToken ct);
}
