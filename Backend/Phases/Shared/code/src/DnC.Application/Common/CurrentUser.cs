using DnC.Domain.Organizations;

namespace DnC.Application.Common;

/// <summary>Who is making the request, read from the access token. Empty in background jobs.</summary>
public interface ICurrentUser
{
    Guid? UserId { get; }

    /// <summary>The sign-in session of the access token (the "sid" claim).</summary>
    Guid? SessionId { get; }

    string? IpAddress { get; }
    string? UserAgent { get; }
    bool IsInRole(string role);
}

/// <summary>
/// The organization of the signed-in client, filled once per request by the OrgMember policy.
/// The database's tenant filter reads <see cref="OrgId"/>, so every query on a client table
/// only ever sees this organization's rows. When it is empty the filter matches nothing:
/// forgetting to set it fails closed.
/// </summary>
public sealed class TenantContext
{
    public Guid? UserId { get; private set; }
    public Guid? OrgId { get; private set; }
    public OrgRole? Role { get; private set; }

    public bool IsResolved => OrgId is not null;
    public bool CanManage => Role is OrgRole.Owner or OrgRole.Admin;

    /// <summary>The org id, for code that only runs after the policy succeeded.</summary>
    public Guid RequiredOrgId => OrgId ?? throw new InvalidOperationException("The organization was not resolved for this request.");

    public Guid RequiredUserId => UserId ?? throw new InvalidOperationException("No signed-in user for this request.");

    public void Set(Guid userId, Guid orgId, OrgRole role)
    {
        UserId = userId;
        OrgId = orgId;
        Role = role;
    }
}

/// <summary>Names of the authorization policies, used by the endpoints and registered in Infrastructure.</summary>
public static class AuthPolicies
{
    /// <summary>Any member of the client's organization (owner, admin, member).</summary>
    public const string OrgMember = "OrgMember";

    /// <summary>Owner or admin: domain, authorization, scans, schedules, members.</summary>
    public const string OrgManager = "OrgManager";

    public const string PlatformAdmin = "PlatformAdmin";
    public const string Expert = "Expert";

    /// <summary>A scanning worker using its API key. Only on /internal/*.</summary>
    public const string Worker = "Worker";
}

public static class PlatformRoles
{
    public const string PlatformAdmin = "PlatformAdmin";
    public const string Expert = "Expert";
}
