using Penloop.Api.Common;
using Penloop.Domain.Scans;

namespace Penloop.Api.Features.Scans;

/// <summary>Phase 8: one schedule per project, daily, weekly or monthly.</summary>
public static class ScheduleEndpoints
{
    public static IEndpointRouteBuilder MapScheduleEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/v1").WithTags("Schedules & expert review").RequireAuthorization(AuthPolicies.OrgMember);

        api.MapGet("/websites/{id:guid}/schedule", async (Guid id, IScheduleService schedules, CancellationToken ct) =>
            {
                var result = await schedules.GetForProjectAsync(id, ct);
                if (!result.Succeeded)
                {
                    return result.Error!.ToProblem();
                }
                return result.Value is null ? Results.Text("null", "application/json") : Results.Ok(result.Value);
            })
            .WithSummary("The project's schedule, or null");

        api.MapPost("/websites/{id:guid}/schedule", async (Guid id, CreateScheduleRequest request, IScheduleService schedules, CancellationToken ct) =>
                (await schedules.CreateAsync(id, request, ct)).ToCreated(s => $"/api/v1/websites/{id}/schedule"))
            .RequireAuthorization(AuthPolicies.OrgManager)
            .Validate<CreateScheduleRequest>()
            .WithSummary("Scan daily, weekly or monthly. Every run checks domain, authorization, scope and limit again");

        api.MapPatch("/schedules/{id:guid}", async (Guid id, UpdateScheduleRequest request, IScheduleService schedules, CancellationToken ct) =>
                (await schedules.UpdateAsync(id, request, ct)).ToOk())
            .RequireAuthorization(AuthPolicies.OrgManager)
            .Validate<UpdateScheduleRequest>()
            .WithSummary("Change the frequency or next run, pause or resume");

        api.MapDelete("/schedules/{id:guid}", async (Guid id, IScheduleService schedules, CancellationToken ct) =>
                (await schedules.DeleteAsync(id, ct)).ToNoContent())
            .RequireAuthorization(AuthPolicies.OrgManager);

        return app;
    }
}
