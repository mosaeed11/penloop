using System.Diagnostics;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Penloop.Domain.Accounts;
using Penloop.Domain.Organizations;
using Penloop.Infrastructure.Common;
using Penloop.Infrastructure.Identity;
using Penloop.Infrastructure.Persistence;

namespace Penloop.Api.Features.Auth;

internal sealed class AuthService(
    AppDbContext db,
    UserManager<ApplicationUser> users,
    IPasswordHasher<ApplicationUser> passwordHasher,
    TokenService tokens,
    MfaLoginTokens mfaTokens,
    IEmailSender email,
    IOptions<JwtOptions> jwtOptions,
    IOptions<LoginProtectionOptions> loginProtection,
    IOptions<FrontendOptions> frontend,
    TimeProvider clock,
    ISessionSignOut signOut,
    ILogger<AuthService> logger) : IAuthService
{
    // forgot-password never answers faster than this, so the response time
    // does not tell an attacker whether the email exists
    private static readonly TimeSpan ForgotPasswordMinDuration = TimeSpan.FromMilliseconds(600);

    // used to spend the same hashing time when the email does not exist
    private static readonly Lazy<string> DummyPasswordHash =
        new(() => new PasswordHasher<ApplicationUser>().HashPassword(new ApplicationUser(), Guid.NewGuid().ToString()));

    public async Task<AuthResult<RegisterResponse>> RegisterAsync(
        RegisterRequest request, ClientInfo client, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var emailAddress = request.Email.Trim();

        // A client that says which version it showed must have shown the current one, not an older one.
        var legal = await CurrentLegalVersionQuery().FirstOrDefaultAsync(ct);
        if (legal is null || (!string.IsNullOrWhiteSpace(request.LegalVersion) && legal.Version != request.LegalVersion.Trim()))
        {
            return AuthResult<RegisterResponse>.Fail(AuthError.LegalVersionMismatch);
        }

        if (await users.FindByEmailAsync(emailAddress) is not null)
        {
            return AuthResult<RegisterResponse>.Fail(AuthError.EmailTaken);
        }

        // UserManager saves through the same AppDbContext, so this one transaction
        // covers the user, the organization, the owner membership and the legal acceptance.
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var user = new ApplicationUser
        {
            UserName = emailAddress,
            Email = emailAddress,
            FullName = request.FullName.Trim(),
            CreatedAt = now
        };

        IdentityResult created;
        try
        {
            created = await users.CreateAsync(user, request.Password);
        }
        catch (DbUpdateException ex) when (IsDuplicateKey(ex))
        {
            // Two sign-ups with the same email at the same moment: both passed the check above,
            // the unique index on the user name let only one of them in.
            await tx.RollbackAsync(ct);
            return AuthResult<RegisterResponse>.Fail(AuthError.EmailTaken);
        }

        if (!created.Succeeded)
        {
            await tx.RollbackAsync(ct);

            if (created.Errors.Any(e => e.Code is "DuplicateEmail" or "DuplicateUserName"))
            {
                return AuthResult<RegisterResponse>.Fail(AuthError.EmailTaken);
            }
            return AuthResult<RegisterResponse>.Fail(AuthError.Validation, IdentityErrors(created, "password"));
        }

        var organization = Organization.Create(request.OrganizationName, user.Id, now);
        db.Organizations.Add(organization);
        db.UserLegalAcceptances.Add(UserLegalAcceptance.Accept(user.Id, legal.Id, client.IpAddress, now));

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        logger.LogInformation("User {UserId} registered with organization {OrgId}", user.Id, organization.Id);
        return AuthResult<RegisterResponse>.Ok(new RegisterResponse(user.Id, organization.Id));
    }

    public async Task<AuthResult<LoginOutcome>> LoginAsync(LoginRequest request, ClientInfo client, CancellationToken ct)
    {
        var emailAddress = request.Email.Trim();

        if (await IsBlockedAsync(emailAddress, client.IpAddress, ct))
        {
            await RecordAttemptAsync(emailAddress, client.IpAddress, succeeded: false, ct);
            return AuthResult<LoginOutcome>.Fail(AuthError.TooManyAttempts);
        }

        var user = await users.FindByEmailAsync(emailAddress);
        if (user is null)
        {
            passwordHasher.VerifyHashedPassword(new ApplicationUser(), DummyPasswordHash.Value, request.Password);
            await RecordAttemptAsync(emailAddress, client.IpAddress, succeeded: false, ct);
            return AuthResult<LoginOutcome>.Fail(AuthError.InvalidCredentials);
        }

        if (!await users.CheckPasswordAsync(user, request.Password))
        {
            await RecordAttemptAsync(emailAddress, client.IpAddress, succeeded: false, ct);
            return AuthResult<LoginOutcome>.Fail(AuthError.InvalidCredentials);
        }

        // Suspended by a platform admin (Identity lockout with no end). Told only after the
        // password is right, so the message doesn't reveal which emails have accounts.
        if (await users.IsLockedOutAsync(user))
        {
            return AuthResult<LoginOutcome>.Fail(AuthError.AccountSuspended);
        }

        if (user.TwoFactorEnabled)
        {
            // The attempt is recorded at /api/v1/auth/login/mfa, once we know if the code is right.
            var ticket = mfaTokens.Create(user.Id, await users.GetSecurityStampAsync(user));
            return AuthResult<LoginOutcome>.Ok(new LoginOutcome(null, ticket));
        }

        var issued = await StartSessionAsync(user, client, ct);
        await RecordAttemptAsync(emailAddress, client.IpAddress, succeeded: true, ct);
        return AuthResult<LoginOutcome>.Ok(new LoginOutcome(issued, null));
    }

    public async Task<AuthResult<LoginOutcome>> CompleteMfaLoginAsync(
        LoginMfaRequest request, ClientInfo client, CancellationToken ct)
    {
        if (!mfaTokens.TryRead(request.MfaToken, out var userId, out var stamp))
        {
            return AuthResult<LoginOutcome>.Fail(AuthError.InvalidMfa);
        }

        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null || !user.TwoFactorEnabled || await users.GetSecurityStampAsync(user) != stamp)
        {
            return AuthResult<LoginOutcome>.Fail(AuthError.InvalidMfa);
        }
        if (await users.IsLockedOutAsync(user))
        {
            return AuthResult<LoginOutcome>.Fail(AuthError.AccountSuspended);
        }

        var emailAddress = user.Email!;
        if (await IsBlockedAsync(emailAddress, client.IpAddress, ct))
        {
            await RecordAttemptAsync(emailAddress, client.IpAddress, succeeded: false, ct);
            return AuthResult<LoginOutcome>.Fail(AuthError.TooManyAttempts);
        }

        bool valid;
        if (!string.IsNullOrWhiteSpace(request.Code))
        {
            valid = await users.VerifyTwoFactorTokenAsync(
                user, TokenOptions.DefaultAuthenticatorProvider, request.Code.Trim());
        }
        else
        {
            var recovery = request.RecoveryCode!.Replace(" ", "").Trim();
            valid = (await users.RedeemTwoFactorRecoveryCodeAsync(user, recovery)).Succeeded;
        }

        if (!valid)
        {
            await RecordAttemptAsync(emailAddress, client.IpAddress, succeeded: false, ct);
            return AuthResult<LoginOutcome>.Fail(AuthError.InvalidMfa);
        }

        var issued = await StartSessionAsync(user, client, ct);
        await RecordAttemptAsync(emailAddress, client.IpAddress, succeeded: true, ct);
        return AuthResult<LoginOutcome>.Ok(new LoginOutcome(issued, null));
    }

    public async Task<AuthResult<IssuedTokens>> RefreshAsync(string refreshToken, ClientInfo client, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var hash = TokenService.HashRefreshToken(refreshToken);

        var session = await db.UserSessions.SingleOrDefaultAsync(s => s.RefreshTokenHash == hash, ct);
        if (session is null)
        {
            // Not the current token of any session. If it is an old one, someone kept a copy.
            await HandlePossibleReuseAsync(hash, now, ct);
            return AuthResult<IssuedTokens>.Fail(AuthError.InvalidRefreshToken);
        }

        if (!session.IsActive(now))
        {
            return AuthResult<IssuedTokens>.Fail(AuthError.InvalidRefreshToken);
        }

        var user = await users.FindByIdAsync(session.UserId.ToString());
        if (user is null || await users.IsLockedOutAsync(user))
        {
            return AuthResult<IssuedTokens>.Fail(AuthError.InvalidRefreshToken);
        }

        // Rotation: the old refresh token stops working the moment a new one is issued,
        // and we remember it so a second use of it can be caught.
        var newRefreshToken = TokenService.CreateRefreshToken();
        var previousHash = session.Rotate(TokenService.HashRefreshToken(newRefreshToken), now);
        db.UsedRefreshTokens.Add(UsedRefreshToken.Record(session.Id, previousHash, now));

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || IsDuplicateKey(ex))
        {
            // Another request rotated this same token a moment ago and won. Nothing was saved here.
            logger.LogInformation("Concurrent refresh for session {SessionId}, this one lost", session.Id);
            return AuthResult<IssuedTokens>.Fail(AuthError.InvalidRefreshToken);
        }

        var (accessToken, accessExpiresAt) = tokens.CreateAccessToken(
            user.Id, session.Id, user.Email!, user.FullName, await users.GetRolesAsync(user));

        return AuthResult<IssuedTokens>.Ok(
            new IssuedTokens(accessToken, accessExpiresAt, newRefreshToken, session.ExpiresAt));
    }

    public async Task LogoutAsync(Guid sessionId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        await db.UserSessions
            .Where(s => s.Id == sessionId && s.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now), ct);
        // bulk updates skip the change tracker, so the realtime side is told directly
        signOut.SessionsEnded([sessionId]);
    }

    public async Task<MeResponse?> GetMeAsync(Guid userId, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return null;
        }

        var roles = (await users.GetRolesAsync(user)).Order().ToList();

        // One organization per user for now (TBD with the team). If that changes,
        // /api/v1/me returns the first one and a separate endpoint lists the rest.
        var membership = await (
                from m in db.OrgMembers
                join o in db.Organizations on m.OrgId equals o.Id
                where m.UserId == userId
                orderby m.JoinedAt
                select new { o.Id, o.Name, m.Role })
            .AsNoTracking()
            .FirstOrDefaultAsync(ct);

        var accountType = roles.Contains(ApplicationRole.PlatformAdmin) ? "admin"
            : roles.Contains(ApplicationRole.Expert) ? "expert"
            : "client";

        return new MeResponse(
            user.Id,
            user.FullName,
            user.Email!,
            user.TwoFactorEnabled,
            accountType,
            roles,
            membership is null
                ? null
                : new MeOrganization(membership.Id, membership.Name, membership.Role.ToString().ToLowerInvariant()));
    }

    public async Task ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken ct)
    {
        var timer = Stopwatch.StartNew();

        try
        {
            var user = await users.FindByEmailAsync(request.Email.Trim());
            if (user is not null)
            {
                var token = await users.GeneratePasswordResetTokenAsync(user);
                var link = $"{frontend.Value.BaseUrl.TrimEnd('/')}/reset-password" +
                           $"?uid={user.Id}&token={Uri.EscapeDataString(token)}";

                await email.SendAsync(
                    user.Email!,
                    "Reset your password",
                    $"<p>Someone asked to reset the password for this account.</p>" +
                    $"<p><a href=\"{link}\">Choose a new password</a>. The link works for 30 minutes.</p>" +
                    $"<p>If it wasn't you, ignore this email.</p>",
                    ct);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The caller gets the same answer either way; the failure is only for our logs.
            logger.LogError(ex, "Sending the password reset email failed");
        }

        var remaining = ForgotPasswordMinDuration - timer.Elapsed;
        if (remaining > TimeSpan.Zero)
        {
            await Task.Delay(remaining, clock, ct);
        }
    }

    public async Task<AuthResult<bool>> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(request.UserId.ToString());
        if (user is null)
        {
            return AuthResult<bool>.Fail(AuthError.InvalidResetToken);
        }

        // Identity checks the token first, then the password rules,
        // and on success changes the security stamp (old MFA tickets and reset links die).
        var result = await users.ResetPasswordAsync(user, request.Token, request.NewPassword);
        if (!result.Succeeded)
        {
            return result.Errors.Any(e => e.Code == "InvalidToken")
                ? AuthResult<bool>.Fail(AuthError.InvalidResetToken)
                : AuthResult<bool>.Fail(AuthError.Validation, IdentityErrors(result, "newPassword"));
        }

        // Sign out every device.
        var now = clock.GetUtcNow();
        var ended = await db.UserSessions.Where(s => s.UserId == user.Id && s.RevokedAt == null).Select(s => s.Id).ToListAsync(ct);
        var revoked = await db.UserSessions
            .Where(s => ended.Contains(s.Id) && s.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now), ct);
        signOut.SessionsEnded(ended);

        logger.LogInformation("Password reset for user {UserId}, {Count} sessions revoked", user.Id, revoked);
        return AuthResult<bool>.Ok(true);
    }

    public async Task<LegalVersionResponse?> GetCurrentLegalVersionAsync(CancellationToken ct) =>
        await CurrentLegalVersionQuery()
            .Select(v => new LegalVersionResponse(v.Version, v.PublishedAt))
            .FirstOrDefaultAsync(ct);

    private IQueryable<LegalVersion> CurrentLegalVersionQuery() =>
        db.LegalVersions.AsNoTracking().OrderByDescending(v => v.PublishedAt);

    private async Task<IssuedTokens> StartSessionAsync(ApplicationUser user, ClientInfo client, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var refreshToken = TokenService.CreateRefreshToken();

        var userAgent = client.UserAgent is { Length: > 512 } ua ? ua[..512] : client.UserAgent;
        var session = UserSession.Start(
            user.Id,
            TokenService.HashRefreshToken(refreshToken),
            userAgent,
            client.IpAddress,
            now,
            TimeSpan.FromDays(jwtOptions.Value.RefreshTokenDays));

        db.UserSessions.Add(session);
        await db.SaveChangesAsync(ct);

        var (accessToken, accessExpiresAt) = tokens.CreateAccessToken(
            user.Id, session.Id, user.Email!, user.FullName, await users.GetRolesAsync(user));

        return new IssuedTokens(accessToken, accessExpiresAt, refreshToken, session.ExpiresAt);
    }

    private async Task HandlePossibleReuseAsync(string tokenHash, DateTimeOffset now, CancellationToken ct)
    {
        var used = await db.UsedRefreshTokens.AsNoTracking()
            .SingleOrDefaultAsync(t => t.TokenHash == tokenHash, ct);
        if (used is null)
        {
            return; // never one of ours
        }

        var grace = TimeSpan.FromSeconds(jwtOptions.Value.RefreshReuseGraceSeconds);
        if (now - used.UsedAt <= grace)
        {
            // Most likely the same browser sent two refreshes at once. Don't punish the user.
            logger.LogInformation("Refresh token reused within the grace window for session {SessionId}", used.SessionId);
            return;
        }

        // Two parties hold tokens from the same session and we can't tell which one is the real user,
        // so both lose it: the real user signs in again, the attacker has nothing left.
        var revoked = await db.UserSessions
            .Where(s => s.Id == used.SessionId && s.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now), ct);
        signOut.SessionsEnded([used.SessionId]);

        logger.LogWarning(
            "Refresh token reuse detected for session {SessionId}, used at {UsedAt}. Session revoked: {Revoked}",
            used.SessionId, used.UsedAt, revoked > 0);
    }

    private static bool IsDuplicateKey(DbUpdateException ex) =>
        ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2627 or 2601 };

    /// <summary>
    /// Two limits, both counted inside the same window and reset by a successful sign-in:
    /// - MaxFailedAttempts for one email from one IP stops a single machine guessing.
    /// - MaxFailedAttemptsPerEmail for one email from any IP stops guessing spread over many IPs.
    ///   The cost: someone who knows a victim's email can block their sign-in for the window.
    ///   The limit is kept higher than the first one so that takes real effort.
    /// </summary>
    private async Task<bool> IsBlockedAsync(string emailAddress, string? ip, CancellationToken ct)
    {
        var options = loginProtection.Value;
        var normalized = emailAddress.Trim().ToLowerInvariant();
        var windowStart = clock.GetUtcNow().AddMinutes(-options.WindowMinutes);

        var forEmail = db.LoginAttempts.AsNoTracking()
            .Where(a => a.Email == normalized && a.CreatedAt >= windowStart);
        var forEmailAndIp = forEmail.Where(a => a.IpAddress == ip);

        return await FailuresSinceLastSuccessAsync(forEmailAndIp, windowStart, ct) >= options.MaxFailedAttempts
            || await FailuresSinceLastSuccessAsync(forEmail, windowStart, ct) >= options.MaxFailedAttemptsPerEmail;
    }

    private static async Task<int> FailuresSinceLastSuccessAsync(
        IQueryable<LoginAttempt> attempts, DateTimeOffset windowStart, CancellationToken ct)
    {
        var lastSuccess = await attempts
            .Where(a => a.Succeeded)
            .MaxAsync(a => (DateTimeOffset?)a.CreatedAt, ct);

        var since = lastSuccess ?? windowStart;
        return await attempts.CountAsync(a => !a.Succeeded && a.CreatedAt > since, ct);
    }

    private async Task RecordAttemptAsync(string emailAddress, string? ip, bool succeeded, CancellationToken ct)
    {
        db.LoginAttempts.Add(LoginAttempt.Record(emailAddress, ip, succeeded, clock.GetUtcNow()));
        await db.SaveChangesAsync(ct);
    }

    // Identity reports every problem in one list. Password rules go under the password field
    // the form sent; anything else (user name or email format) goes under "email".
    private static Dictionary<string, string[]> IdentityErrors(IdentityResult result, string passwordField) =>
        result.Errors
            .GroupBy(e => e.Code.StartsWith("Password", StringComparison.Ordinal) ? passwordField : "email")
            .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray());
}
