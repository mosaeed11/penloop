using Penloop.Api.Common;
using Penloop.Domain.Reports;

namespace Penloop.Api.Features.Reports;

/// <summary>Phase 7: the PDF report of a scan.</summary>
public static class ReportEndpoints
{
    public static IEndpointRouteBuilder MapReportEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/v1").WithTags("Findings & reports").RequireAuthorization(AuthPolicies.OrgMember);

        api.MapPost("/scans/{id:guid}/report/generate", async (Guid id, IReportService reports, CancellationToken ct) =>
            {
                var result = await reports.RequestAsync(id, ct);
                return result.Succeeded
                    ? Results.Accepted($"/api/v1/scans/{id}/report/pdf", result.Value)
                    : result.Error!.ToProblem();
            })
            .WithSummary("Build the PDF in the background. Poll GET .../report/pdf");

        api.MapGet("/scans/{id:guid}/report/pdf", async (Guid id, IReportService reports, CancellationToken ct) =>
            {
                var result = await reports.DownloadAsync(id, ct);
                if (!result.Succeeded)
                {
                    return result.Error!.ToProblem();
                }

                var (status, file) = result.Value;
                if (file is not null)
                {
                    return Results.File(file.Content, "application/pdf", file.FileName);
                }

                // not ready: 202 while it is being built, 409 when it failed
                return status.Status == ReportStatus.Pending
                    ? Results.Json(status, statusCode: StatusCodes.Status202Accepted)
                    : Results.Problem(statusCode: StatusCodes.Status409Conflict, title: status.FailureReason,
                        extensions: new Dictionary<string, object?> { ["code"] = "report_failed" });
            })
            .WithSummary("Download the PDF (organization members only), or 202 while it is still being prepared");

        return app;
    }
}
