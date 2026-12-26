using Penloop.Api.Common;

namespace Penloop.Api.Features.Findings;

/// <summary>Phases 6–7: findings, their history, and comparing two scans.</summary>
public static class FindingEndpoints
{
    public static IEndpointRouteBuilder MapFindingEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/v1").WithTags("Findings & reports").RequireAuthorization(AuthPolicies.OrgMember);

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

        api.MapGet("/scans/{id:guid}/compare", async (Guid id, Guid? with, IFindingService findings, CancellationToken ct) =>
                (await findings.CompareAsync(id, with, ct)).ToOk())
            .WithSummary("This scan next to another completed one (?with=, the one before it when empty): new, fixed, persistent, reopened, regression");

        return app;
    }
}
