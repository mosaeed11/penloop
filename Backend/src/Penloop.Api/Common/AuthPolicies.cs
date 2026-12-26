namespace Penloop.Api.Common;

/// <summary>Names of the authorization policies, used by the endpoints and registered in AuthorizationSetup.</summary>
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
