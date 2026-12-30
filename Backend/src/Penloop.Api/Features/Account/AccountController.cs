using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Penloop.Api.Common;

namespace Penloop.Api.Features.Account;

[ApiController]
[Authorize]
[Route("api/v1/account")]
public sealed class AccountController(AccountService account) : ControllerBase
{
    [HttpGet("profile")]
    public async Task<ActionResult<ApiResponse<ProfileResponse>>> GetProfile(CancellationToken ct) =>
        Ok(ApiResponse.Ok(await account.GetProfileAsync(ct)));

    [HttpPut("profile")]
    public async Task<ActionResult<ApiResponse<ProfileResponse>>> UpdateProfile(UpdateProfileRequest request, CancellationToken ct) =>
        Ok(ApiResponse.Ok(await account.UpdateProfileAsync(request, ct), "Saved."));

    /// <summary>Step 1: returns the secret for the authenticator app.</summary>
    [HttpPost("2fa/configure")]
    public async Task<ActionResult<ApiResponse<TwoFactorSetupResponse>>> ConfigureTwoFactor(CancellationToken ct) =>
        Ok(ApiResponse.Ok(await account.StartTwoFactorAsync(ct)));

    /// <summary>Step 2: one correct code turns 2FA on and returns the recovery codes.</summary>
    [HttpPost("2fa/confirm")]
    [EnableRateLimiting(RateLimits.Auth)]
    public async Task<ActionResult<ApiResponse<RecoveryCodesResponse>>> ConfirmTwoFactor(TwoFactorCodeRequest request, CancellationToken ct) =>
        Ok(ApiResponse.Ok(await account.ConfirmTwoFactorAsync(request.Code, ct), "Two-factor authentication is on. Keep the recovery codes somewhere safe."));

    [HttpPost("2fa/disable")]
    [EnableRateLimiting(RateLimits.Auth)]
    public async Task<ActionResult<ApiResponse<object>>> DisableTwoFactor(TwoFactorCodeRequest request, CancellationToken ct)
    {
        await account.DisableTwoFactorAsync(request.Code, ct);
        return Ok(ApiResponse.Done("Two-factor authentication is off."));
    }

    [HttpGet("sessions")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<SessionResponse>>>> Sessions(CancellationToken ct) =>
        Ok(ApiResponse.Ok(await account.SessionsAsync(ct)));

    [HttpDelete("sessions/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> RevokeSession(Guid id, CancellationToken ct)
    {
        await account.RevokeSessionAsync(id, ct);
        return Ok(ApiResponse.Done("The session was ended."));
    }

    /// <summary>"Revoke all other sessions": everything except the one making this call.</summary>
    [HttpDelete("sessions")]
    public async Task<ActionResult<ApiResponse<object>>> RevokeOtherSessions(CancellationToken ct)
    {
        await account.RevokeOtherSessionsAsync(ct);
        return Ok(ApiResponse.Done("All other sessions were ended."));
    }
}
