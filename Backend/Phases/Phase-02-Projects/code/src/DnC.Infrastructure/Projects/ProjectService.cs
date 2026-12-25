using DnC.Application.Common;
using DnC.Application.Projects;
using DnC.Domain.Projects;
using DnC.Infrastructure.Audit;
using DnC.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DnC.Infrastructure.Projects;

/// <summary>
/// Projects of the caller's organization. Every query here goes through the tenant filter,
/// so an id from another organization simply isn't found (404, not 403: we don't confirm it exists).
/// </summary>
public sealed class ProjectService(AppDbContext db, TenantContext tenant, AuditTrail audit, TimeProvider clock) : IProjectService
{
    public async Task<PagedResult<ProjectListItem>> ListAsync(ProjectListQuery query, CancellationToken ct)
    {
        var projects = db.Projects.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            projects = projects.Where(p => p.Name.Contains(term)
                || db.Domains.Any(d => d.ProjectId == p.Id && d.Hostname.Contains(term)));
        }

        var page = await (
                from p in projects
                join d in db.Domains on p.Id equals d.ProjectId
                orderby p.CreatedAt descending, p.Id descending
                select new ProjectListItem(p.Id, p.Name, d.Hostname, d.Status, null, p.CreatedAt))
            .ToPagedAsync(new PageQuery(query.Page, query.PageSize), ct);

        var lastScans = await ProjectReadModel.LatestScansAsync(db, page.Items.Select(i => i.Id).ToList(), completedOnly: false, ct);
        return page with
        {
            Items = page.Items
                .Select(i => lastScans.TryGetValue(i.Id, out var s) ? i with { LastScan = ProjectReadModel.Brief(s) } : i)
                .ToList()
        };
    }

    public async Task<Result<ProjectDetails>> CreateAsync(CreateProjectRequest request, CancellationToken ct)
    {
        Hostname.TryNormalize(request.Domain, out var hostname); // shape already checked by the validator

        if (await db.Domains.AnyAsync(d => d.Hostname == hostname, ct))
        {
            return Error.Conflict("domain_already_added", $"{hostname} is already a project in your organization.");
        }

        var now = clock.GetUtcNow();
        var project = Project.Create(tenant.RequiredOrgId, request.Name, request.Notes, tenant.RequiredUserId, now);
        var domain = ProjectDomain.Create(project.OrgId, project.Id, hostname);

        db.Projects.Add(project);
        db.Domains.Add(domain);
        audit.Add("project.created", "project", project.Id, project.OrgId, new { project.Name, domain = hostname });

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsDuplicateKey())
        {
            return Error.Conflict("domain_already_added", $"{hostname} is already a project in your organization.");
        }

        return await GetAsync(project.Id, ct);
    }

    public async Task<Result<ProjectDetails>> GetAsync(Guid projectId, CancellationToken ct)
    {
        var details = await ProjectReadModel.LoadAsync(db, projectId, clock.GetUtcNow(), ct);
        return details is null ? Error.NotFound("Project") : details;
    }

    public async Task<Result<ProjectDetails>> UpdateAsync(Guid projectId, UpdateProjectRequest request, CancellationToken ct)
    {
        var project = await db.Projects.FirstOrDefaultAsync(p => p.Id == projectId, ct);
        if (project is null)
        {
            return Error.NotFound("Project");
        }

        project.UpdateDetails(request.Name, request.Notes, notesProvided: request.Notes is not null, clock.GetUtcNow());
        audit.Add("project.updated", "project", project.Id, project.OrgId, new { request.Name, notesChanged = request.Notes is not null });
        await db.SaveChangesAsync(ct);

        return await GetAsync(projectId, ct);
    }

    public Task<DashboardResponse> GetDashboardAsync(CancellationToken ct) =>
        ProjectReadModel.DashboardAsync(db, ct);
}
