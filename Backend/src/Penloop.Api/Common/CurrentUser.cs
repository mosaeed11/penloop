using System.Security.Claims;
using Penloop.Domain.Enums;
using Penloop.Infrastructure.Security;

namespace Penloop.Api.Common;

/// <summary>Who is calling. Every query filters by OrganizationId from here, never by an id the client sends.</summary>
public sealed class CurrentUser(IHttpContextAccessor accessor)
{
    private ClaimsPrincipal Principal => accessor.HttpContext!.User;

    public Guid UserId => Guid.Parse(Principal.FindFirstValue(PenloopClaims.UserId)!);
    public Guid SessionId => Guid.Parse(Principal.FindFirstValue(PenloopClaims.SessionId)!);
    public Guid OrganizationId => Guid.Parse(Principal.FindFirstValue(PenloopClaims.OrganizationId)!);
    public UserRole Role => Enum.Parse<UserRole>(Principal.FindFirstValue(PenloopClaims.Role)!);
}

/// <summary>Who may do what. Reading is open to every member of the organization.</summary>
public static class Roles
{
    public const string Owner = nameof(UserRole.Owner);

    /// <summary>Websites, scope and members.</summary>
    public const string Managers = $"{nameof(UserRole.Owner)},{nameof(UserRole.Admin)}";

    /// <summary>Start and stop scans, ask for a re-test or an expert.</summary>
    public const string Testers = $"{Managers},{nameof(UserRole.SecurityEngineer)}";

    /// <summary>PenLoop's own experts. Not a role in an organization: it comes from users.is_expert.</summary>
    public const string Expert = "Expert";
}
