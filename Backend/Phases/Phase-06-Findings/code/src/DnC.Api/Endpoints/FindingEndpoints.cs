using DnC.Api.Common;
using DnC.Application.Common;
using DnC.Application.Findings;

namespace DnC.Api.Endpoints;

/// <summary>Phases 6–7: findings, comparing two scans, and the PDF report.</summary>
public static class FindingEndpoints
{
    public static IEndpointRouteBuilder MapFindingEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").WithTags("Findings & reports").RequireAuthorization(AuthPolicies.OrgMember);

        api.MapGet("/scans/{id:guid}/findings", async (Guid id, [AsParameters] FindingQuery query, IFindingService findings, CancellationToken ct) =>
                (await findings.ListForScanAsync(id, query, ct)).ToOk())
            .WithSummary("Findings of a scan, Critical first. Filters: ?severity=&status=&endpoint=&includeFalsePositives=");

        api.MapGet("/findings/{id:guid}", async (Guid id, IFindingService findings, CancellationToken ct) =>
                (await findings.GetAsync(id, ct)).ToOk())
            .WithSummary("One finding with its masked evidence and remediation");

        api.MapPatch("/findings/{id:guid}", async (Guid id, UpdateFindingRequest request, IFindingService findings, CancellationToken ct) =>
                (await findings.UpdateAsync(id, request, ct)).ToOk())
            .RequireAuthorization(AuthPolicies.OrgManager)
            .Validate<UpdateFindingRequest>()
            .WithSummary("Mark or unmark as a false positive (with a reason). Nothing else can be edited");

        api.MapGet("/findings/{id:guid}/history", async (Guid id, IFindingService findings, CancellationToken ct) =>
                (await findings.HistoryAsync(id, ct)).ToOk())
            .WithSummary("How this finding appeared across the project's scans");

        api.MapGet("/projects/{id:guid}/compare", async (Guid id, Guid scan1, Guid scan2, IFindingService findings, CancellationToken ct) =>
                (await findings.CompareAsync(id, scan1, scan2, ct)).ToOk())
            .WithSummary("Two completed scans side by side: new, fixed, persistent, reopened, regression");

        api.MapPost("/scans/{id:guid}/report/generate", async (Guid id, IReportService reports, CancellationToken ct) =>
            {
                var result = await reports.RequestAsync(id, ct);
                return result.Succeeded
                    ? Results.Accepted($"/api/scans/{id}/report", result.Value)
                    : result.Error!.ToProblem();
            })
            .WithSummary("Build the PDF in the background. Poll GET .../report");

        api.MapGet("/scans/{id:guid}/report", async (Guid id, IReportService reports, CancellationToken ct) =>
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
                return status.Status == Domain.Reports.ReportStatus.Pending
                    ? Results.Json(status, statusCode: StatusCodes.Status202Accepted)
                    : Results.Problem(statusCode: StatusCodes.Status409Conflict, title: status.FailureReason,
                        extensions: new Dictionary<string, object?> { ["code"] = "report_failed" });
            })
            .WithSummary("Download the PDF (organization members only), or 202 while it is still being prepared");

        return app;
    }
}
