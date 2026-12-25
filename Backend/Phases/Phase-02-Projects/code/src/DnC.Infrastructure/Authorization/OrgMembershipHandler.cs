using DnC.Application.Common;
using DnC.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;

namespace DnC.Infrastructure.Authorization;

/// <summary>The caller must belong to an organization; with ManagersOnly, as its owner or admin.</summary>
public sealed record OrgMembershipRequirement(bool ManagersOnly) : IAuthorizationRequirement;

/// <summary>
/// Looks up the caller's organization once per request and stores it in <see cref="TenantContext"/>,
/// which the database's tenant filter reads. The organization always comes from the database,
/// never from the URL or the body, so nobody can ask for another organization's data.
/// The role is read on every request, so a demoted admin loses access at once, not when the token expires.
/// </summary>
public sealed class OrgMembershipHandler(AppDbContext db, TenantContext tenant) : AuthorizationHandler<OrgMembershipRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, OrgMembershipRequirement requirement)
    {
        if (!tenant.IsResolved)
        {
            if (!Guid.TryParse(context.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId))
            {
                return;
            }

            // One organization per user for now (TBD); the oldest membership wins if that changes.
            var membership = await db.OrgMembers.AsNoTracking()
                .Where(m => m.UserId == userId)
                .OrderBy(m => m.JoinedAt)
                .Select(m => new { m.OrgId, m.Role })
                .FirstOrDefaultAsync();

            if (membership is null)
            {
                return; // experts and admins have no organization: 403 on client endpoints
            }

            tenant.Set(userId, membership.OrgId, membership.Role);
        }

        if (!requirement.ManagersOnly || tenant.CanManage)
        {
            context.Succeed(requirement);
        }
    }
}
