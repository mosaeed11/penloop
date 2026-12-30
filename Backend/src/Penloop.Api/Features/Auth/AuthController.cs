using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Penloop.Api.Common;

namespace Penloop.Api.Features.Auth;

[ApiController]
[Route("api/v1/auth")]
[EnableRateLimiting(RateLimits.Auth)]
public sealed class AuthController(AuthService auth, IWebHostEnvironment environment) : ControllerBase
{
    private const string RefreshCookie = "penloop_refresh";

    [HttpPost("register")]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> Register(RegisterRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, Respond(await auth.RegisterAsync(request, Device, ct)));

    [HttpPost("accept-invitation")]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> AcceptInvitation(AcceptInvitationRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, Respond(await auth.AcceptInvitationAsync(request, Device, ct)));

    [HttpPost("login")]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> Login(LoginRequest request, CancellationToken ct)
    {
        var signedIn = await auth.LoginAsync(request, Device, ct);
        return Ok(signedIn is null
            ? ApiResponse.Ok(new AuthResponse(TwoFactorRequired: true), "Enter the code from your authenticator app.")
            : Respond(signedIn));
    }

    [HttpPost("refresh")]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> Refresh(RefreshRequest? request, CancellationToken ct)
    {
        if (request?.RefreshToken is { } fromBody)
        {
            return Ok(Respond(await auth.RefreshAsync(fromBody, ct)));
        }

        // A token that came in the cookie goes back in the cookie, even if a script adds the mobile header.
        return Ok(Respond(await auth.RefreshAsync(Request.Cookies[RefreshCookie], ct), cookieOnly: true));
    }

    /// <summary>The answer is the same when the email has no account.</summary>
    [HttpPost("forgot-password")]
    public async Task<ActionResult<ApiResponse<object>>> ForgotPassword(ForgotPasswordRequest request, CancellationToken ct)
    {
        await auth.ForgotPasswordAsync(request.Email, ct);
        return Ok(ApiResponse.Done("If this email has an account, a link to choose a new password is on its way."));
    }

    [HttpPost("reset-password")]
    public async Task<ActionResult<ApiResponse<object>>> ResetPassword(ResetPasswordRequest request, CancellationToken ct)
    {
        await auth.ResetPasswordAsync(request, ct);
        return Ok(ApiResponse.Done("Your password was changed. Sign in with the new one."));
    }

    [HttpPost("logout")]
    public async Task<ActionResult<ApiResponse<object>>> Logout(RefreshRequest? request, CancellationToken ct)
    {
        await auth.LogoutAsync(request?.RefreshToken ?? Request.Cookies[RefreshCookie], ct);
        Response.Cookies.Delete(RefreshCookie, CookieOptions(null));
        return Ok(ApiResponse.Done("Signed out."));
    }

    private Device Device => new(Request.Headers.UserAgent.ToString(), HttpContext.Connection.RemoteIpAddress?.ToString());

    private ApiResponse<AuthResponse> Respond(SignedIn signedIn, bool cookieOnly = false)
    {
        // A script in a browser must not be able to read the refresh token. The mobile app has no cookies, so it gets it in the body.
        var isMobile = !cookieOnly && Request.Headers["X-Client"] == "mobile";
        if (!isMobile)
        {
            Response.Cookies.Append(RefreshCookie, signedIn.RefreshToken, CookieOptions(signedIn.RefreshTokenExpiresAt));
        }

        var user = signedIn.User;
        return ApiResponse.Ok(new AuthResponse(
            false, signedIn.AccessToken, signedIn.AccessTokenExpiresAt, isMobile ? signedIn.RefreshToken : null,
            new AuthUser(user.Id, user.FullName, user.Email, user.Role, user.OrganizationId, user.Organization!.Name, user.IsExpert)));
    }

    private CookieOptions CookieOptions(DateTime? expires) => new()
    {
        HttpOnly = true,
        Secure = Request.IsHttps || !environment.IsDevelopment(),
        SameSite = SameSiteMode.Lax,
        Path = "/api/v1/auth",
        Expires = expires
    };
}
