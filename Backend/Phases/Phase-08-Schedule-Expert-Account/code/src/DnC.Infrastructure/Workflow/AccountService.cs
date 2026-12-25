using System.Text.Encodings.Web;
using DnC.Application.Common;
using DnC.Application.Workflow;
using DnC.Infrastructure.Audit;
using DnC.Infrastructure.Auth;
using Microsoft.Extensions.Options;
using DnC.Infrastructure.Identity;
using DnC.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DnC.Infrastructure.Workflow;

/// <summary>The signed-in user's own account: profile, password, two-factor sign-in and sessions.</summary>
public sealed class AccountService(
    AppDbContext db,
    UserManager<ApplicationUser> users,
    ICurrentUser current,
    AuditTrail audit,
    IEmailSender email,
    IOptions<FrontendOptions> frontend,
    TimeProvider clock) : IAccountService
{
    /// <summary>Shown in the authenticator app next to the code. The product name is still TBD.</summary>
    private const string Issuer = "Divide And Conquer";

    private Guid UserId => current.UserId ?? throw new InvalidOperationException("No signed-in user.");

    public async Task<Result<AccountResponse>> GetAsync(CancellationToken ct)
    {
        var user = await users.FindByIdAsync(UserId.ToString());
        if (user is null)
        {
            return Error.NotFound("Account");
        }

        var membership = await (
                from m in db.OrgMembers.AsNoTracking()
                join o in db.Organizations.AsNoTracking() on m.OrgId equals o.Id
                where m.UserId == user.Id
                select new { o.Name, m.Role })
            .FirstOrDefaultAsync(ct);

        return new AccountResponse(user.Id, user.FullName, user.Email!, user.EmailConfirmed, user.TwoFactorEnabled,
            membership?.Name, membership?.Role.ToString().ToLowerInvariant(), [.. await users.GetRolesAsync(user)]);
    }

    public async Task<Result<AccountResponse>> UpdateAsync(UpdateAccountRequest request, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(UserId.ToString());
        if (user is null)
        {
            return Error.NotFound("Account");
        }

        user.FullName = request.FullName.Trim();
        var result = await users.UpdateAsync(user);
        if (!result.Succeeded)
        {
            return Error.Validation("fullName", string.Join(" ", result.Errors.Select(e => e.Description)));
        }
        return await GetAsync(ct);
    }

    public async Task<Result> ChangePasswordAsync(ChangePasswordRequest request, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(UserId.ToString());
        if (user is null)
        {
            return Error.NotFound("Account");
        }

        var result = await users.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded)
        {
            var wrongPassword = result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.PasswordMismatch));
            return wrongPassword
                ? Error.Validation("currentPassword", "The current password is wrong.")
                : Error.Validation("newPassword", string.Join(" ", result.Errors.Select(e => e.Description)));
        }

        // every other device has to sign in again with the new password
        await RevokeOtherSessionsAsync(ct);
        audit.Add("account.password_changed", "user", user.Id, null);
        await db.SaveChangesAsync(ct);
        return Result.Success;
    }

    public async Task<Result<MfaSetupResponse>> BeginMfaAsync(CancellationToken ct)
    {
        var user = await users.FindByIdAsync(UserId.ToString());
        if (user is null)
        {
            return Error.NotFound("Account");
        }
        if (user.TwoFactorEnabled)
        {
            return Error.Conflict("mfa_already_enabled", "Two-factor sign-in is already on.");
        }

        // A fresh key each time setup starts, so an abandoned setup can't be finished later by someone else.
        await users.ResetAuthenticatorKeyAsync(user);
        var key = (await users.GetAuthenticatorKeyAsync(user))!;
        var uri = $"otpauth://totp/{UrlEncoder.Default.Encode(Issuer)}:{UrlEncoder.Default.Encode(user.Email!)}" +
                  $"?secret={key}&issuer={UrlEncoder.Default.Encode(Issuer)}&digits=6";
        return new MfaSetupResponse(FormatKey(key), uri);
    }

    public async Task<Result<MfaEnabledResponse>> ConfirmMfaAsync(MfaCodeRequest request, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(UserId.ToString());
        if (user is null)
        {
            return Error.NotFound("Account");
        }
        if (user.TwoFactorEnabled)
        {
            return Error.Conflict("mfa_already_enabled", "Two-factor sign-in is already on.");
        }
        if (await users.GetAuthenticatorKeyAsync(user) is null)
        {
            return Error.Conflict("mfa_setup_not_started", "Start the setup first.");
        }

        // switched on only after the first code works, so a typo in the app setup can't lock the user out
        var code = request.Code.Replace(" ", "").Replace("-", "");
        if (!await users.VerifyTwoFactorTokenAsync(user, TokenOptions.DefaultAuthenticatorProvider, code))
        {
            return Error.Validation("code", "That code is not right. Check the time on your phone and try again.");
        }

        await users.SetTwoFactorEnabledAsync(user, true);
        var recoveryCodes = await users.GenerateNewTwoFactorRecoveryCodesAsync(user, 10);
        audit.Add("account.mfa_enabled", "user", user.Id, null);
        await db.SaveChangesAsync(ct);
        return new MfaEnabledResponse([.. recoveryCodes!]);
    }

    public async Task<Result> DisableMfaAsync(MfaCodeRequest request, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(UserId.ToString());
        if (user is null)
        {
            return Error.NotFound("Account");
        }
        if (!user.TwoFactorEnabled)
        {
            return Error.Conflict("mfa_not_enabled", "Two-factor sign-in is already off.");
        }

        var code = request.Code.Replace(" ", "").Replace("-", "");
        if (!await users.VerifyTwoFactorTokenAsync(user, TokenOptions.DefaultAuthenticatorProvider, code))
        {
            return Error.Validation("code", "That code is not right.");
        }

        await users.SetTwoFactorEnabledAsync(user, false);
        await users.ResetAuthenticatorKeyAsync(user);
        audit.Add("account.mfa_disabled", "user", user.Id, null);
        await db.SaveChangesAsync(ct);
        return Result.Success;
    }

    public async Task<IReadOnlyList<SessionView>> SessionsAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var sessionId = current.SessionId;
        return await db.UserSessions.AsNoTracking()
            .Where(s => s.UserId == UserId && s.RevokedAt == null && s.ExpiresAt > now)
            .OrderByDescending(s => s.LastUsedAt)
            .Select(s => new SessionView(s.Id, s.UserAgent, s.IpAddress, s.CreatedAt, s.LastUsedAt, s.Id == sessionId))
            .ToListAsync(ct);
    }

    public async Task<Result> RevokeSessionAsync(Guid sessionId, CancellationToken ct)
    {
        var session = await db.UserSessions.FirstOrDefaultAsync(s => s.Id == sessionId && s.UserId == UserId, ct);
        if (session is null)
        {
            return Error.NotFound("Session");
        }

        session.Revoke(clock.GetUtcNow()); // its access token stops working on the next request
        audit.Add("account.session_revoked", "session", session.Id, null);
        await db.SaveChangesAsync(ct);
        return Result.Success;
    }

    public async Task<Result<MfaEnabledResponse>> NewRecoveryCodesAsync(MfaCodeRequest request, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(UserId.ToString());
        if (user is null)
        {
            return Error.NotFound("Account");
        }
        if (!user.TwoFactorEnabled)
        {
            return Error.Conflict("mfa_not_enabled", "Turn on two-factor sign-in first.");
        }

        var code = request.Code.Replace(" ", "").Replace("-", "");
        if (!await users.VerifyTwoFactorTokenAsync(user, TokenOptions.DefaultAuthenticatorProvider, code))
        {
            return Error.Validation("code", "That code is not right.");
        }

        // the old codes stop working: lost or used up codes are why people ask for new ones
        var codes = await users.GenerateNewTwoFactorRecoveryCodesAsync(user, 10);
        audit.Add("account.recovery_codes_regenerated", "user", user.Id, null);
        await db.SaveChangesAsync(ct);
        return new MfaEnabledResponse([.. codes!]);
    }

    public async Task<Result> SendEmailConfirmationAsync(CancellationToken ct)
    {
        var user = await users.FindByIdAsync(UserId.ToString());
        if (user is null)
        {
            return Error.NotFound("Account");
        }
        if (user.EmailConfirmed)
        {
            return Error.Conflict("email_already_confirmed", "This email is already confirmed.");
        }

        var token = await users.GenerateEmailConfirmationTokenAsync(user);
        var link = $"{frontend.Value.BaseUrl.TrimEnd('/')}/verify-email?uid={user.Id}&token={Uri.EscapeDataString(token)}";
        await email.SendAsync(user.Email!, "Confirm your email",
            $"<p>Confirm that this is your email address for Divide And Conquer.</p><p><a href=\"{link}\">Confirm email</a></p>", ct);
        return Result.Success;
    }

    private async Task RevokeOtherSessionsAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var others = await db.UserSessions
            .Where(s => s.UserId == UserId && s.RevokedAt == null && s.Id != current.SessionId)
            .ToListAsync(ct);
        foreach (var session in others)
        {
            session.Revoke(now);
        }
    }

    private static string FormatKey(string key) =>
        string.Join(' ', Enumerable.Range(0, (key.Length + 3) / 4).Select(i => key.Substring(i * 4, Math.Min(4, key.Length - i * 4)))).ToLowerInvariant();
}
