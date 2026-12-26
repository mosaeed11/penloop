using Penloop.Api.Common;
using Penloop.Domain.Findings;
using Penloop.Domain.Reports;
using Penloop.Domain.Workers;

namespace Penloop.Api.Features.Workers;

/// <summary>
/// The worker API. Only machines with a worker key reach it (X-Worker-Key header); user tokens are
/// not accepted here, and the worker key is not accepted anywhere else.
/// </summary>
public static class WorkerEndpoints
{
    public static IEndpointRouteBuilder MapWorkerEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/internal").WithTags("Worker API").RequireAuthorization(AuthPolicies.Worker);

        api.MapPost("/workers/heartbeat", async (HeartbeatRequest request, IWorkerApi workers, CancellationToken ct) =>
                Results.Ok(await workers.HeartbeatAsync(request, ct)))
            .WithSummary("Every 10–30 seconds. The answer carries pending commands (stop_scan, restart_worker, disable_worker)");

        api.MapPost("/scans/claim", async (IWorkerApi workers, CancellationToken ct) =>
                await workers.ClaimAsync(ct) is { } job ? Results.Ok(job) : Results.NoContent())
            .WithSummary("Take the oldest queued scan. 204 when there is nothing to do");

        api.MapPost("/scans/{id:guid}/progress", async (Guid id, ProgressRequest request, IWorkerApi workers, CancellationToken ct) =>
                (await workers.ProgressAsync(id, request, ct)).ToOk())
            .Validate<ProgressRequest>()
            .WithSummary("Report the current stage. cancelRequested=true means stop gracefully");

        api.MapPost("/scans/{id:guid}/findings", async (Guid id, ReportFindingsRequest request, IWorkerApi workers, CancellationToken ct) =>
                (await workers.ReportFindingsAsync(id, request, ct)).ToOk())
            .Validate<ReportFindingsRequest>()
            .WithSummary("Send findings in batches of up to 200. Evidence is masked before it is stored");

        api.MapPost("/scans/{id:guid}/complete", async (Guid id, CompleteScanRequest request, IWorkerApi workers, CancellationToken ct) =>
                (await workers.CompleteAsync(id, request, ct)).ToNoContent())
            .Validate<CompleteScanRequest>()
            .WithSummary("The scan finished. Send every place that was really tested: only those can turn a missing finding into fixed");

        api.MapPost("/scans/{id:guid}/fail", async (Guid id, FailScanRequest request, IWorkerApi workers, CancellationToken ct) =>
                (await workers.FailAsync(id, request, ct)).ToNoContent())
            .Validate<FailScanRequest>();

        api.MapPost("/scans/{id:guid}/cancelled", async (Guid id, IWorkerApi workers, CancellationToken ct) =>
                (await workers.ConfirmCancelledAsync(id, ct)).ToNoContent())
            .WithSummary("The worker stopped after a cancel request");

        return app;
    }
}
