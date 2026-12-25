using DnC.Application.Projects;
using DnC.Domain.Methodology;
using DnC.Domain.Projects;
using DnC.Domain.Scans;
using DnC.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DnC.Infrastructure.Projects;

/// <summary>Read-only queries that build the project page and the dashboard.</summary>
internal static class ProjectReadModel
{
    public static async Task<ProjectDetails?> LoadAsync(AppDbContext db, Guid projectId, DateTimeOffset now, CancellationToken ct)
    {
        var row = await (
                from p in db.Projects.AsNoTracking()
                join d in db.Domains.AsNoTracking() on p.Id equals d.ProjectId
                where p.Id == projectId
                select new { Project = p, Domain = d })
            .FirstOrDefaultAsync(ct);

        if (row is null)
        {
            return null;
        }

        var (project, domain) = (row.Project, row.Domain);

        var authorizations = await db.ScanAuthorizations.AsNoTracking()
            .Where(a => a.ProjectId == projectId)
            .OrderByDescending(a => a.AcceptedAt)
            .Take(20)
            .ToListAsync(ct);
        var active = authorizations.FirstOrDefault(a => a.IsActive(now));

        var scans = await db.Scans.AsNoTracking()
            .Where(s => s.ProjectId == projectId)
            .OrderByDescending(s => s.QueuedAt)
            .Take(20)
            .ToListAsync(ct);
        var lastScan = scans.FirstOrDefault();
        var lastCompleted = scans.FirstOrDefault(s => s.Status == ScanStatus.Completed);

        // A newer methodology than the one the last completed scan used: worth scanning again.
        var latestMethodology = await db.MethodologyVersions.AsNoTracking()
            .Where(v => v.Status == MethodologyStatus.Released)
            .OrderByDescending(v => v.ReleasedAt)
            .Select(v => (Guid?)v.Id)
            .FirstOrDefaultAsync(ct);
        var needsReassessment = lastCompleted is not null && latestMethodology is { } latest && lastCompleted.MethodologyVersionId != latest;

        var timeline = new List<TimelineEntry> { new(project.CreatedAt, "project_created", project.Name) };
        foreach (var s in scans)
        {
            timeline.Add(new TimelineEntry(s.QueuedAt, "scan_queued", s.Trigger.ToString().ToLowerInvariant()));
            if (s.FinishedAt is { } finishedAt)
            {
                timeline.Add(new TimelineEntry(finishedAt, $"scan_{s.Status.ToString().ToLowerInvariant()}",
                    s.Status == ScanStatus.Completed ? $"{s.Summary.Total} findings" : s.FailureReason));
            }
        }
        if (domain.VerifiedAt is { } verifiedAt)
        {
            timeline.Add(new TimelineEntry(verifiedAt, "domain_verified", domain.Hostname));
        }
        foreach (var a in authorizations)
        {
            timeline.Add(new TimelineEntry(a.AcceptedAt, "authorization_signed", $"{a.Profile}, until {a.ExpiresAt:yyyy-MM-dd}"));
            if (a.RevokedAt is { } revokedAt)
            {
                timeline.Add(new TimelineEntry(revokedAt, "authorization_revoked", a.RevokedReason?.ToString()));
            }
        }

        return new ProjectDetails(
            project.Id,
            project.Name,
            project.Notes,
            new DomainInfo(domain.Hostname, domain.Status, domain.VerifiedAt, domain.LastCheckedAt, domain.LastCheckOutcome),
            active is null ? null : new AuthorizationBrief(active.Id, active.Profile, active.InScope, active.OutOfScope, active.AcceptedAt, active.ExpiresAt),
            lastScan is null ? null : Brief(lastScan),
            !domain.IsVerified ? NextStep.VerifyDomain
                : active is null ? NextStep.Authorize
                : lastScan is { IsActive: true } ? NextStep.WaitForScan
                : NextStep.StartScan,
            needsReassessment,
            [.. timeline.OrderByDescending(t => t.At)],
            project.CreatedAt,
            project.UpdatedAt);
    }

    public static async Task<DashboardResponse> DashboardAsync(AppDbContext db, CancellationToken ct)
    {
        var projects = await (
                from p in db.Projects.AsNoTracking()
                join d in db.Domains.AsNoTracking() on p.Id equals d.ProjectId
                orderby p.Name
                select new { p.Id, p.Name, d.Hostname, d.Status })
            .ToListAsync(ct);

        var lastScans = await LatestScansAsync(db, projects.Select(p => p.Id).ToList(), completedOnly: false, ct);
        var lastCompleted = await LatestScansAsync(db, projects.Select(p => p.Id).ToList(), completedOnly: true, ct);

        var items = projects.Select(p => new DashboardProject(
                p.Id, p.Name, p.Hostname, p.Status,
                lastScans.TryGetValue(p.Id, out var last) ? Brief(last) : null,
                lastCompleted.TryGetValue(p.Id, out var done) ? Brief(done) : null))
            .ToList();

        var open = lastCompleted.Values.Select(s => s.Summary).ToList();
        return new DashboardResponse(
            items.Count,
            lastScans.Values.Count(s => s.IsActive),
            open.Sum(x => x.Critical),
            open.Sum(x => x.High),
            open.Sum(x => x.Medium),
            open.Sum(x => x.Low),
            open.Sum(x => x.Info),
            open.Sum(x => x.Regression),
            items);
    }

    /// <summary>The newest scan of each project (or newest completed one), in one query.</summary>
    public static async Task<Dictionary<Guid, Scan>> LatestScansAsync(AppDbContext db, List<Guid> projectIds, bool completedOnly, CancellationToken ct)
    {
        var scans = db.Scans.AsNoTracking().Where(s => projectIds.Contains(s.ProjectId));
        if (completedOnly)
        {
            scans = scans.Where(s => s.Status == ScanStatus.Completed);
        }

        var latest = await scans
            .Where(s => !scans.Any(o => o.ProjectId == s.ProjectId && o.QueuedAt > s.QueuedAt))
            .ToListAsync(ct);
        return latest.GroupBy(s => s.ProjectId).ToDictionary(g => g.Key, g => g.First());
    }

    public static ScanBrief Brief(Scan s) => new(s.Id, s.Status, s.Stage, s.QueuedAt, s.FinishedAt, s.Summary);
}
