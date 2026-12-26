using Penloop.Domain.Accounts;
using Penloop.Domain.Organizations;
using Penloop.Infrastructure.Common;

namespace Penloop.Api.Features.Auth;

// Request and response bodies for the /api/v1/auth endpoints.
// These are the shapes the React app sends and receives, so renaming a property is a breaking change.

/// <summary>LegalVersion can be left out: the terms published at that moment are recorded as the accepted ones.</summary>
public sealed record RegisterRequest(
    string FullName,
    string Email,
    string Password,
    string OrganizationName,
    string? LegalVersion = null);

public sealed record RegisterResponse(Guid UserId, Guid OrganizationId);

public sealed record LoginRequest(string Email, string Password);

/// <summary>
/// Either MfaRequired is true and MfaToken is set (call /api/v1/auth/login/mfa next),
/// or AccessToken is set and the refresh token went out as an HttpOnly cookie.
/// </summary>
public sealed record LoginResponse(
    bool MfaRequired,
    string? MfaToken,
    string? AccessToken,
    DateTimeOffset? AccessTokenExpiresAt)
{
    public static LoginResponse NeedsMfa(string mfaToken) => new(true, mfaToken, null, null);

    public static LoginResponse SignedIn(string accessToken, DateTimeOffset expiresAt) =>
        new(false, null, accessToken, expiresAt);
}

/// <summary>Send Code (6 digits from the authenticator app) or RecoveryCode, not both.</summary>
public sealed record LoginMfaRequest(string MfaToken, string? Code, string? RecoveryCode);

public sealed record ForgotPasswordRequest(string Email);

public sealed record ResetPasswordRequest(Guid UserId, string Token, string NewPassword);

public sealed record MeResponse(
    Guid Id,
    string FullName,
    string Email,
    bool MfaEnabled,
    string AccountType,
    IReadOnlyList<string> PlatformRoles,
    MeOrganization? Organization);

public sealed record MeOrganization(Guid Id, string Name, string Role);

public sealed record LegalVersionResponse(string Version, DateTimeOffset PublishedAt);
