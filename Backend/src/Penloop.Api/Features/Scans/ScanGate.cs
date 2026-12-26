using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Penloop.Domain.Authorizations;
using Penloop.Domain.Methodology;
using Penloop.Domain.Projects;
using Penloop.Domain.Scans;
using Penloop.Infrastructure.Common;
using Penloop.Infrastructure.Persistence;

namespace Penloop.Api.Features.Scans;

public sealed record ScanPermit(ScanAuthorization Authorization, MethodologyVersion Methodology);

/// <summary>
/// The checks that must pass before any scan is queued, by a person or by the scheduler.
/// One place, so a scheduled run can never skip a rule that a manual start enforces.
/// Order matters: the first failed rule is the reason the client sees.
/// </summary>
public sealed class ScanGate(AppDbContext db, IOptions<ScanOptions> options)
{
    /// <summary>
    /// The caller must already know the project belongs to the right organization: these queries
    /// ignore the tenant filter so the scheduler (which has no signed-in user) can use them too.
    /// </summary>
    public async Task<Result<ScanPermit>> CheckAsync(Guid projectId, DateTimeOffset now, CancellationToken ct)
    {
        var domain = await db.Domains.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(d => d.ProjectId == projectId, ct);
        if (domain is null)
        {
            return Error.NotFound("Project");
        }
        if (!domain.IsVerified)
        {
            return Error.Forbidden("domain_not_verified", "Verify the domain before scanning it.");
        }

        var authorization = await db.ScanAuthorizations.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.ProjectId == projectId && a.RevokedAt == null)
            .OrderByDescending(a => a.AcceptedAt)
            .FirstOrDefaultAsync(ct);
        if (authorization is null)
        {
            return Error.Forbidden("no_active_authorization", "Sign an authorization for this project first.");
        }
        if (!authorization.IsActive(now))
        {
            return Error.Forbidden("authorization_expired", "The authorization has expired. Sign a new one to scan again.");
        }
        if (authorization.Hostname != domain.Hostname || !authorization.Covers(domain.Hostname))
        {
            return Error.Forbidden("domain_out_of_scope",
                $"{domain.Hostname} is not inside the signed scope. Sign a new authorization that includes it.");
        }

        if (options.Value.MonthlyLimitPerOrg is { } limit)
        {
            var monthStart = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);
            var used = await db.Scans.IgnoreQueryFilters()
                .CountAsync(s => s.OrgId == authorization.OrgId && s.QueuedAt >= monthStart, ct);
            if (used >= limit)
            {
                return Error.Forbidden("monthly_scan_limit_reached", $"Your organization has used its {limit} scans for this month.");
            }
        }

        if (await db.Scans.IgnoreQueryFilters().AnyAsync(s => s.ProjectId == projectId
                && (s.Status == ScanStatus.Queued || s.Status == ScanStatus.Running || s.Status == ScanStatus.Cancelling), ct))
        {
            return Error.Conflict("scan_already_running", "A scan of this project is already queued or running.");
        }

        var methodology = await db.MethodologyVersions.AsNoTracking()
            .Where(v => v.Status == MethodologyStatus.Released)
            .OrderByDescending(v => v.ReleasedAt)
            .FirstOrDefaultAsync(ct);
        if (methodology is null)
        {
            return Error.Conflict("no_methodology_released", "No methodology version is released yet. Ask the platform team.");
        }

        return new ScanPermit(authorization, methodology);
    }
}
