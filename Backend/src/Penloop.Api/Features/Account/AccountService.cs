using Microsoft.EntityFrameworkCore;
using Penloop.Api.Common;
using Penloop.Domain.Entities;
using Penloop.Domain.Enums;
using Penloop.Infrastructure.Persistence;
using Penloop.Infrastructure.Security;

namespace Penloop.Api.Features.Account;

public sealed class AccountService(PenloopDbContext db, TwoFactorService twoFactor, LoginGuard guard, CurrentUser user, TimeProvider clock)
{
    public async Task<ProfileResponse> GetProfileAsync(CancellationToken ct) => ToProfile(await MeAsync(ct));

    public async Task<ProfileResponse> UpdateProfileAsync(UpdateProfileRequest request, CancellationToken ct)
    {
        var me = await MeAsync(ct);
        me.FullName = request.FullName.Trim();
        if (request.OrganizationName?.Trim() is { Length: > 0 } name && name != me.Organization!.Name)
        {
            if (me.Role != UserRole.Owner)
            {
                throw ApiException.Forbidden("Only the owner can rename the organization.");
            }
            me.Organization.Name = name;
        }
        await db.SaveChangesAsync(ct);
        return ToProfile(me);
    }

    public async Task<TwoFactorSetupResponse> StartTwoFactorAsync(CancellationToken ct)
    {
        var me = await MeAsync(ct);
        if (me.TwoFactorEnabled)
        {
            // otherwise a stolen session could replace the owner's app with its own
            throw ApiException.Conflict("Two-factor authentication is already on. Turn it off with a code first.");
        }
        var (secret, uri) = twoFactor.StartSetup(me);
        await db.SaveChangesAsync(ct);
        return new TwoFactorSetupResponse(secret, uri);
    }

    public async Task<RecoveryCodesResponse> ConfirmTwoFactorAsync(string code, CancellationToken ct)
    {
        var me = await MeAsync(ct);
        if (me.TwoFactorEnabled || me.TwoFactorSecret is null)
        {
            throw ApiException.Conflict("Start the two-factor setup first.");
        }
        CheckCode(me, twoFactor.VerifyCode(me, code));

        me.TwoFactorEnabled = true;
        var codes = twoFactor.CreateRecoveryCodes(me);
        await db.SaveChangesAsync(ct);
        return new RecoveryCodesResponse(codes);
    }

    public async Task DisableTwoFactorAsync(string code, CancellationToken ct)
    {
        var me = await MeAsync(ct);
        if (!me.TwoFactorEnabled)
        {
            throw ApiException.Conflict("Two-factor authentication is not on.");
        }
        CheckCode(me, twoFactor.VerifyCode(me, code) || twoFactor.UseRecoveryCode(me, code));

        TwoFactorService.Disable(me);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<SessionResponse>> SessionsAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var current = user.SessionId;
        return await MySessions.Where(s => s.ExpiresAt > now)
            .OrderByDescending(s => s.CreatedAt)
            .Select(s => new SessionResponse(s.Id, s.DeviceInfo, s.IpAddress, s.CreatedAt, s.ExpiresAt, s.Id == current))
            .ToListAsync(ct);
    }

    public async Task RevokeSessionAsync(Guid id, CancellationToken ct)
    {
        if (await RevokeAsync(MySessions.Where(s => s.Id == id), ct) == 0)
        {
            throw ApiException.NotFound("The session");
        }
    }

    public Task RevokeOtherSessionsAsync(CancellationToken ct)
    {
        var current = user.SessionId;
        return RevokeAsync(MySessions.Where(s => s.Id != current), ct);
    }

    private IQueryable<UserSession> MySessions
    {
        get
        {
            var me = user.UserId;
            return db.UserSessions.Where(s => s.UserId == me && !s.IsRevoked);
        }
    }

    private static Task<int> RevokeAsync(IQueryable<UserSession> sessions, CancellationToken ct) =>
        sessions.ExecuteUpdateAsync(s => s.SetProperty(x => x.IsRevoked, true), ct);

    private Task<User> MeAsync(CancellationToken ct)
    {
        var me = user.UserId;
        return db.Users.Include(u => u.Organization).FirstAsync(u => u.Id == me, ct);
    }

    private void CheckCode(User me, bool correct)
    {
        guard.EnsureAllowed(me.Email);
        if (!correct)
        {
            guard.Failed(me.Email);
            throw ApiException.BadRequest("The code is not correct.");
        }
    }

    private static ProfileResponse ToProfile(User me) => new(
        me.Id, me.FullName, me.Email, me.Role, me.TwoFactorEnabled, TwoFactorService.RecoveryCodesLeft(me),
        new OrganizationResponse(me.Organization!.Id, me.Organization.Name, me.Organization.PlanTier, me.Organization.BillingCycle));
}
