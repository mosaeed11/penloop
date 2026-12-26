namespace Penloop.Api.Features.Auth;

public sealed class JwtOptions
{
    public const string Section = "Jwt";

    public string Issuer { get; set; } = "dnc-api";
    public string Audience { get; set; } = "dnc-web";

    /// <summary>At least 32 bytes. Lives in user-secrets locally and in an environment variable on the server.</summary>
    public string SigningKey { get; set; } = "";

    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 14;

    /// <summary>
    /// An old refresh token that comes back within this many seconds is treated as two requests
    /// from the same browser racing each other (React fired two refreshes), not as theft.
    /// It gets a 401 but the session survives. After this window, reuse revokes the session.
    /// </summary>
    public int RefreshReuseGraceSeconds { get; set; } = 10;
}

public sealed class LoginProtectionOptions
{
    public const string Section = "LoginProtection";

    /// <summary>Failed attempts allowed for one email from one IP inside the window.</summary>
    public int MaxFailedAttempts { get; set; } = 5;

    /// <summary>Failed attempts allowed for one email from all IPs together inside the window.</summary>
    public int MaxFailedAttemptsPerEmail { get; set; } = 20;
    public int WindowMinutes { get; set; } = 15;
}

public sealed class FrontendOptions
{
    public const string Section = "Frontend";

    /// <summary>Where the React app runs. Used to build links in emails.</summary>
    public string BaseUrl { get; set; } = "http://localhost:5173";

    public bool IsPublicHttps =>
        Uri.TryCreate(BaseUrl, UriKind.Absolute, out var url) && url.Scheme == Uri.UriSchemeHttps && !url.IsLoopback;
}
