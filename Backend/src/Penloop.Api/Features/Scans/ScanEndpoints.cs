using Penloop.Api.Common;
using Penloop.Domain.Findings;
using Penloop.Domain.Scans;

namespace Penloop.Api.Features.Scans;

/// <summary>Phases 4–5: starting, following and cancelling scans, history and results.</summary>
public static class ScanEndpoints
{
    public static IEndpointRouteBuilder MapScanEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/v1").WithTags("Scans").RequireAuthorization(AuthPolicies.OrgMember);

        api.MapPost("/websites/{id:guid}/scans", async (Guid id, IScanService scans, CancellationToken ct) =>
                (await scans.StartAsync(id, ct)).ToCreated(s => $"/api/v1/scans/{s.Id}"))
            .RequireAuthorization(AuthPolicies.OrgManager)
            .WithSummary("Start a scan. Refused with the reason when the domain, authorization, scope or limit don't allow it");

        api.MapGet("/websites/{id:guid}/scans", async (Guid id, EnumQuery<ScanStatus>? status, DateTimeOffset? from, DateTimeOffset? to,
                int? page, int? pageSize, IScanService scans, CancellationToken ct) =>
                (await scans.ListForProjectAsync(id, new ScanHistoryQuery(status?.Value, from, to, page, pageSize), ct)).ToOk())
            .WithSummary("Scan history of a project, newest first. The first completed scan is the baseline. from is included, to is not; without an offset they are UTC");

        api.MapGet("/scans/{id:guid}", async (Guid id, IScanService scans, CancellationToken ct) =>
                (await scans.GetAsync(id, ct)).ToOk())
            .WithSummary("Status and stage: queued → recon → enumeration → testing → reporting → completed / failed");

        api.MapPost("/scans/{id:guid}/cancel", async (Guid id, IScanService scans, CancellationToken ct) =>
                (await scans.CancelAsync(id, ct)).ToOk())
            .RequireAuthorization(AuthPolicies.OrgManager)
            .WithSummary("Ask the scan to stop. A queued scan stops at once; a running one stops gracefully");

        api.MapGet("/scans/{id:guid}/result", async (Guid id, IScanService scans, CancellationToken ct) =>
                (await scans.GetResultAsync(id, ct)).ToOk())
            .WithSummary("Severity counts, and what is new, fixed or back since the previous scan");

        return app;
    }
}
