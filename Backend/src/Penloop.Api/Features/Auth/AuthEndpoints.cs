using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;
using Penloop.Api.Common;

namespace Penloop.Api.Features.Auth;

public static class AuthEndpoints
{
    public const string RateLimitPolicy = "auth";

    // The refresh token lives in an HttpOnly cookie: JavaScript in the React app can't read it,
    // so an XSS bug can't steal it. The short-lived access token stays in memory on the client.
    private const string RefreshCookie = "dnc_refresh";
    // Only /api/v1/auth/refresh needs it, so the browser doesn't attach it to every other API call.
    private const string RefreshCookiePath = "/api/v1/auth/refresh";

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/v1").WithTags("Auth");

        // The only endpoints open without a token. Everything else falls under the fallback policy.
        var publicAuth = api.MapGroup("/auth").AllowAnonymous().RequireRateLimiting(RateLimitPolicy);

        publicAuth.MapPost("/register", Register)
            .Validate<RegisterRequest>()
            .WithSummary("Create a user and their organization");

        publicAuth.MapPost("/login", Login)
            .Validate<LoginRequest>()
            .WithSummary("Sign in. Returns an access token, or mfaRequired + mfaToken");

        publicAuth.MapPost("/login/mfa", LoginMfa)
            .Validate<LoginMfaRequest>()
            .WithSummary("Second step of sign-in when MFA is on");

        publicAuth.MapPost("/refresh", Refresh)
            .WithSummary("New access token from the refresh cookie");

        publicAuth.MapPost("/forgot-password", ForgotPassword)
            .Validate<ForgotPasswordRequest>()
            .WithSummary("Email a reset link. Same answer whether the email exists or not");

        publicAuth.MapPost("/reset-password", ResetPassword)
            .Validate<ResetPasswordRequest>()
            .WithSummary("Set a new password and sign out every device");

        api.MapGet("/legal/current", CurrentLegalVersion)
            .AllowAnonymous()
            .WithSummary("The terms the register form shows");

        api.MapPost("/auth/logout", Logout)
            .RequireAuthorization()
            .WithSummary("Sign out this device only");

        api.MapGet("/me", Me)
            .RequireAuthorization()
            .WithSummary("Current user, organization and role");

        return app;
    }

    private static async Task<IResult> Register(
        RegisterRequest request, IAuthService auth, HttpContext http, CancellationToken ct)
    {
        var result = await auth.RegisterAsync(request, ClientOf(http), ct);
        return result.Succeeded
            ? Results.Created("/api/v1/me", result.Value)
            : ToProblem(result.Error!.Value, result.Details);
    }

    private static async Task<IResult> Login(
        LoginRequest request, IAuthService auth, HttpContext http, CancellationToken ct)
    {
        var result = await auth.LoginAsync(request, ClientOf(http), ct);
        return result.Succeeded ? SignedIn(result.Value!, http) : ToProblem(result.Error!.Value, result.Details);
    }

    private static async Task<IResult> LoginMfa(
        LoginMfaRequest request, IAuthService auth, HttpContext http, CancellationToken ct)
    {
        var result = await auth.CompleteMfaLoginAsync(request, ClientOf(http), ct);
        return result.Succeeded ? SignedIn(result.Value!, http) : ToProblem(result.Error!.Value, result.Details);
    }

    private static async Task<IResult> Refresh(IAuthService auth, HttpContext http, CancellationToken ct)
    {
        var refreshToken = http.Request.Cookies[RefreshCookie];
        if (string.IsNullOrEmpty(refreshToken))
        {
            return ToProblem(AuthError.InvalidRefreshToken, null);
        }

        var result = await auth.RefreshAsync(refreshToken, ClientOf(http), ct);
        if (!result.Succeeded)
        {
            ClearRefreshCookie(http);
            return ToProblem(result.Error!.Value, result.Details);
        }

        var tokens = result.Value!;
        SetRefreshCookie(http, tokens);
        return Results.Ok(LoginResponse.SignedIn(tokens.AccessToken, tokens.AccessTokenExpiresAt));
    }

    private static async Task<IResult> Logout(ClaimsPrincipal user, IAuthService auth, HttpContext http, CancellationToken ct)
    {
        if (Guid.TryParse(user.FindFirstValue(JwtRegisteredClaimNames.Sid), out var sessionId))
        {
            await auth.LogoutAsync(sessionId, ct);
        }
        ClearRefreshCookie(http);
        return Results.NoContent();
    }

    private static async Task<IResult> Me(ClaimsPrincipal user, IAuthService auth, CancellationToken ct)
    {
        if (!Guid.TryParse(user.FindFirstValue(JwtRegisteredClaimNames.Sub), out var userId))
        {
            return Results.Unauthorized();
        }

        var me = await auth.GetMeAsync(userId, ct);
        return me is null ? Results.Unauthorized() : Results.Ok(me);
    }

    private static async Task<IResult> ForgotPassword(ForgotPasswordRequest request, IAuthService auth, CancellationToken ct)
    {
        await auth.ForgotPasswordAsync(request, ct);
        return Results.Accepted(value: new
        {
            message = "If an account exists for this email, we sent a link to reset the password."
        });
    }

    private static async Task<IResult> ResetPassword(ResetPasswordRequest request, IAuthService auth, CancellationToken ct)
    {
        var result = await auth.ResetPasswordAsync(request, ct);
        return result.Succeeded ? Results.NoContent() : ToProblem(result.Error!.Value, result.Details);
    }

    private static async Task<IResult> CurrentLegalVersion(IAuthService auth, CancellationToken ct)
    {
        var version = await auth.GetCurrentLegalVersionAsync(ct);
        return version is null
            ? Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "No terms version has been published yet.")
            : Results.Ok(version);
    }

    private static IResult SignedIn(LoginOutcome outcome, HttpContext http)
    {
        if (outcome.MfaToken is not null)
        {
            return Results.Ok(LoginResponse.NeedsMfa(outcome.MfaToken));
        }

        var tokens = outcome.Tokens!;
        SetRefreshCookie(http, tokens);
        return Results.Ok(LoginResponse.SignedIn(tokens.AccessToken, tokens.AccessTokenExpiresAt));
    }

    private static void SetRefreshCookie(HttpContext http, IssuedTokens tokens) =>
        http.Response.Cookies.Append(RefreshCookie, tokens.RefreshToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = RefreshCookiePath,
            Expires = tokens.RefreshTokenExpiresAt
        });

    private static void ClearRefreshCookie(HttpContext http) =>
        http.Response.Cookies.Delete(RefreshCookie, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = RefreshCookiePath
        });

    private static ClientInfo ClientOf(HttpContext http) =>
        new(http.Connection.RemoteIpAddress?.ToString(), http.Request.Headers.UserAgent.ToString());

    private static IResult ToProblem(AuthError error, IReadOnlyDictionary<string, string[]>? details) => error switch
    {
        AuthError.Validation when details is not null =>
            Results.ValidationProblem(details.ToDictionary(d => d.Key, d => d.Value)),
        AuthError.EmailTaken =>
            Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "This email is already registered."),
        AuthError.LegalVersionMismatch =>
            Results.Problem(statusCode: StatusCodes.Status400BadRequest,
                title: "The terms you accepted are not the current version. Reload the page and accept them again."),
        AuthError.InvalidCredentials =>
            Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Email or password is incorrect."),
        AuthError.TooManyAttempts =>
            Results.Problem(statusCode: StatusCodes.Status429TooManyRequests,
                title: "Too many failed attempts. Try again in 15 minutes."),
        AuthError.InvalidMfa =>
            Results.Problem(statusCode: StatusCodes.Status401Unauthorized,
                title: "The code is wrong or the sign-in expired. Start again if it keeps failing."),
        AuthError.InvalidRefreshToken =>
            Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Session expired. Sign in again."),
        AuthError.InvalidResetToken =>
            Results.Problem(statusCode: StatusCodes.Status400BadRequest,
                title: "This reset link is invalid or has expired. Ask for a new one."),
        AuthError.AccountSuspended =>
            Results.Problem(statusCode: StatusCodes.Status403Forbidden,
                title: "This account is suspended. Contact the platform team.",
                extensions: new Dictionary<string, object?> { ["code"] = "account_suspended" }),
        _ => Results.Problem(statusCode: StatusCodes.Status400BadRequest)
    };
}
