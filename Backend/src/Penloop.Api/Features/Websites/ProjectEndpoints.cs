using Penloop.Api.Common;
using Penloop.Domain.Projects;

namespace Penloop.Api.Features.Websites;

/// <summary>Phase 2: the client dashboard and projects.</summary>
public static class ProjectEndpoints
{
    public static IEndpointRouteBuilder MapProjectEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/v1").WithTags("Projects").RequireAuthorization(AuthPolicies.OrgMember);

        api.MapGet("/dashboard", async (IProjectService projects, CancellationToken ct) =>
                Results.Ok(await projects.GetDashboardAsync(ct)))
            .WithSummary("Summary of every project in the organization");

        api.MapGet("/websites", async ([AsParameters] ProjectListQuery query, IProjectService projects, CancellationToken ct) =>
                Results.Ok(await projects.ListAsync(query, ct)))
            .WithSummary("Projects of the organization, newest first (?page, ?pageSize, ?search)");

        api.MapPost("/websites", async (CreateProjectRequest request, IProjectService projects, CancellationToken ct) =>
                (await projects.CreateAsync(request, ct)).ToCreated(p => $"/api/v1/websites/{p.Id}"))
            .RequireAuthorization(AuthPolicies.OrgManager)
            .Validate<CreateProjectRequest>()
            .WithSummary("Add a project; its domain starts unverified");

        api.MapGet("/websites/{id:guid}", async (Guid id, IProjectService projects, CancellationToken ct) =>
                (await projects.GetAsync(id, ct)).ToOk())
            .WithSummary("Project, domain status, current authorization, last scan and the next allowed step");

        api.MapPatch("/websites/{id:guid}", async (Guid id, UpdateProjectRequest request, IProjectService projects, CancellationToken ct) =>
                (await projects.UpdateAsync(id, request, ct)).ToOk())
            .RequireAuthorization(AuthPolicies.OrgManager)
            .Validate<UpdateProjectRequest>()
            .WithSummary("Rename or change notes. The domain has its own endpoint");

        return app;
    }
}
