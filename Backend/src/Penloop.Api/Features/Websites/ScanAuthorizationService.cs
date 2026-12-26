using Microsoft.EntityFrameworkCore;
using Penloop.Api.Features.Scans;
using Penloop.Domain.Authorizations;
using Penloop.Domain.Projects;
using Penloop.Infrastructure.Audit;
using Penloop.Infrastructure.Common;
using Penloop.Infrastructure.Persistence;

namespace Penloop.Api.Features.Websites;

/// <summary>
/// The signed permission to test. Enforced here, not only in the UI: the scope must sit inside the
/// verified domain, the terms version must be the current one, and a new signature replaces the old
/// one in the same transaction, so there is never more than one active authorization per project.
/// </summary>
public sealed class ScanAuthorizationService(
    AppDbContext db,
    TenantContext tenant,
    ICurrentUser user,
    AuditTrail audit,
    ScanCanceller scans,
    TimeProvider clock) : IScanAuthorizationService
{
    public async Task<Result<AuthorizationResponse?>> GetActiveAsync(Guid projectId, CancellationToken ct)
    {
        if (!await db.Projects.AnyAsync(p => p.Id == projectId, ct))
        {
            return Error.NotFound("Project");
        }

        var now = clock.GetUtcNow();
        var active = await db.ScanAuthorizations.AsNoTracking()
            .Where(a => a.ProjectId == projectId && a.RevokedAt == null && a.ExpiresAt > now)
            .OrderByDescending(a => a.AcceptedAt)
            .FirstOrDefaultAsync(ct);

        return Result<AuthorizationResponse?>.Ok(active is null ? null : ToResponse(active, now));
    }

    public async Task<Result<IReadOnlyList<AuthorizationResponse>>> HistoryAsync(Guid projectId, CancellationToken ct)
    {
        if (!await db.Projects.AnyAsync(p => p.Id == projectId, ct))
        {
            return Error.NotFound("Project");
        }

        var now = clock.GetUtcNow();
        var all = await db.ScanAuthorizations.AsNoTracking()
            .Where(a => a.ProjectId == projectId)
            .OrderByDescending(a => a.AcceptedAt)
            .ToListAsync(ct);

        return all.Select(a => ToResponse(a, now)).ToList();
    }

    public Task<Result<AuthorizationResponse>> SignAsync(Guid projectId, SignAuthorizationRequest request, CancellationToken ct) =>
        scans.RunWithRetryAsync(() => SignOnceAsync(projectId, request, ct), ct);

    public Task<Result> RevokeAsync(Guid projectId, CancellationToken ct) =>
        scans.RunWithRetryAsync(() => RevokeOnceAsync(projectId, ct), ct);

    private async Task<Result<AuthorizationResponse>> SignOnceAsync(Guid projectId, SignAuthorizationRequest request, CancellationToken ct)
    {
        var domain = await db.Domains.FirstOrDefaultAsync(d => d.ProjectId == projectId, ct);
        if (domain is null)
        {
            return Error.NotFound("Project");
        }
        if (!domain.IsVerified)
        {
            return Error.Conflict("domain_not_verified", "Verify the domain before signing an authorization.");
        }

        var now = clock.GetUtcNow();
        if (request.ExpiresAt <= now)
        {
            return Error.Validation("expiresAt", "The expiry date must be in the future.");
        }

        var currentTerms = await db.LegalVersions.AsNoTracking()
            .OrderByDescending(v => v.PublishedAt).Select(v => v.Version).FirstOrDefaultAsync(ct);
        if (currentTerms is null || request.PolicyVersion != currentTerms)
        {
            return Error.Validation("policyVersion", "These are not the current terms. Reload the page and accept them again.");
        }

        var inScope = NormalizeScope(request.InScope, domain.Hostname, "inScope", out var inScopeError);
        if (inScopeError is not null)
        {
            return inScopeError;
        }
        var outOfScope = NormalizeScope(request.OutOfScope ?? [], domain.Hostname, "outOfScope", out var outError);
        if (outError is not null)
        {
            return outError;
        }

        var replaced = await db.ScanAuthorizations.Where(a => a.ProjectId == projectId && a.RevokedAt == null).ToListAsync(ct);
        foreach (var old in replaced)
        {
            old.Revoke(AuthorizationRevokeReason.ReplacedByNewAuthorization, now);
            audit.Add("authorization.revoked", "authorization", old.Id, old.OrgId, new { reason = "replaced_by_new_authorization" });
        }
        if (replaced.Count > 0)
        {
            // The running scan was allowed by the old scope; the new scope needs a new scan.
            await scans.CancelActiveForProjectAsync(projectId, "The authorization was replaced.", ct);
        }

        var authorization = ScanAuthorization.Sign(
            domain, inScope, outOfScope, request.Profile, request.RulesOfEngagement, currentTerms,
            tenant.RequiredUserId, user.IpAddress, request.ExpiresAt, now);
        db.ScanAuthorizations.Add(authorization);

        audit.Add("authorization.accepted", "authorization", authorization.Id, authorization.OrgId, new
        {
            projectId,
            authorization.Hostname,
            authorization.InScope,
            authorization.OutOfScope,
            profile = authorization.Profile.ToString(),
            authorization.ExpiresAt,
            authorization.PolicyVersion
        });

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsDuplicateKey())
        {
            // someone signed for this project at the same moment, and theirs is the one in force
            db.ChangeTracker.Clear();
            return Error.Conflict("authorization_signed_concurrently",
                "Another authorization for this project was signed at the same moment. Reload the page to see it.");
        }
        return ToResponse(authorization, now);
    }

    private async Task<Result> RevokeOnceAsync(Guid projectId, CancellationToken ct)
    {
        if (!await db.Projects.AnyAsync(p => p.Id == projectId, ct))
        {
            return Error.NotFound("Project");
        }

        var now = clock.GetUtcNow();
        var active = await db.ScanAuthorizations.Where(a => a.ProjectId == projectId && a.RevokedAt == null).ToListAsync(ct);
        if (active.Count == 0)
        {
            return Error.Conflict("no_active_authorization", "There is no active authorization to revoke.");
        }

        foreach (var authorization in active)
        {
            authorization.Revoke(AuthorizationRevokeReason.RevokedByClient, now);
            audit.Add("authorization.revoked", "authorization", authorization.Id, authorization.OrgId, new { reason = "revoked_by_client" });
        }
        await scans.CancelActiveForProjectAsync(projectId, "The client revoked the authorization.", ct);

        await db.SaveChangesAsync(ct);
        return Result.Success;
    }

    private static List<string> NormalizeScope(IReadOnlyList<string> entries, string hostname, string field, out Error? error)
    {
        var result = new List<string>();
        var bad = new List<string>();
        foreach (var entry in entries)
        {
            if (ScopeRules.TryNormalize(entry, hostname, out var normalized))
            {
                result.Add(normalized);
            }
            else
            {
                bad.Add(entry);
            }
        }

        error = bad.Count == 0
            ? null
            : Error.Validation(field, $"Not inside the verified domain {hostname}: {string.Join(", ", bad.Take(5))}. " +
                                      "Use hosts like shop.example.com or *.example.com.");
        return result;
    }

    internal static AuthorizationResponse ToResponse(ScanAuthorization a, DateTimeOffset now) => new(
        a.Id, a.ProjectId, a.Hostname, a.InScope, a.OutOfScope, a.Profile, a.RulesOfEngagement, a.PolicyVersion,
        a.AcceptedBy, a.AcceptedAt, a.ExpiresAt, a.IsActive(now), a.RevokedAt, a.RevokedReason);
}
