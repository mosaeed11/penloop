using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Penloop.Api.Common;
using Penloop.Domain.Entities;
using Penloop.Domain.Enums;
using Penloop.Infrastructure.Email;
using Penloop.Infrastructure.Persistence;
using Penloop.Infrastructure.Security;

namespace Penloop.Api.Features.Auth;

public sealed record SignedIn(User User, string AccessToken, DateTime AccessTokenExpiresAt, string RefreshToken, DateTime RefreshTokenExpiresAt);

public sealed record Device(string? Name, string? IpAddress);

public sealed class AuthService(
    PenloopDbContext db, JwtTokenService tokens, TwoFactorService twoFactor, IPasswordHasher<User> passwords, LoginGuard guard,
    IEmailSender email, EmailMessages messages, TimeProvider clock, ILogger<AuthService> logger)
{
    private const string WrongLogin = "The email or password is not correct.";

    // Verified against when the email does not exist, so both cases take the same time.
    private static readonly string DummyHash = new PasswordHasher<User>().HashPassword(null!, Guid.NewGuid().ToString());

    private static readonly TimeSpan ResetLifetime = TimeSpan.FromHours(1);

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<SignedIn> RegisterAsync(RegisterRequest request, Device device, CancellationToken ct)
    {
        var organization = new Organization { Name = request.OrganizationName.Trim(), CreatedAt = Now };
        var user = NewUser(organization, request.FullName, request.Email, request.Password, UserRole.Owner);
        db.Add(organization);
        return await SaveNewUserAsync(user, device, ct);
    }

    public async Task<SignedIn> AcceptInvitationAsync(AcceptInvitationRequest request, Device device, CancellationToken ct)
    {
        var hash = SecretHasher.Hash(request.Token.Trim());
        var invitation = await db.OrganizationInvitations.Include(i => i.Organization)
            .FirstOrDefaultAsync(i => i.Token == hash && i.Status == InvitationStatus.Pending && i.ExpiresAt > Now, ct)
            ?? throw ApiException.NotFound("This invitation");

        // It may be cancelled or used right now, so the status is checked again while changing it.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var accepted = await db.OrganizationInvitations.Where(i => i.Id == invitation.Id && i.Status == InvitationStatus.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.Status, InvitationStatus.Accepted), ct);
        if (accepted == 0)
        {
            throw ApiException.NotFound("This invitation");
        }

        var user = NewUser(invitation.Organization!, request.FullName, invitation.Email, request.Password, invitation.Role);
        var signedIn = await SaveNewUserAsync(user, device, ct);
        await transaction.CommitAsync(ct);
        return signedIn;
    }

    /// <returns>Null when the password is right but a 2FA code is still needed.</returns>
    public async Task<SignedIn?> LoginAsync(LoginRequest request, Device device, CancellationToken ct)
    {
        var address = NormalizeEmail(request.Email);
        guard.EnsureAllowed(address);

        var user = await db.Users.Include(u => u.Organization).FirstOrDefaultAsync(u => u.Email == address, ct);
        var check = passwords.VerifyHashedPassword(user!, user?.PasswordHash ?? DummyHash, request.Password);
        if (user is null || check == PasswordVerificationResult.Failed)
        {
            guard.Failed(address);
            logger.LogWarning("Failed sign-in for user {UserId} from {IpAddress}", user?.Id, device.IpAddress);
            throw ApiException.Unauthorized(WrongLogin);
        }

        if (user.TwoFactorEnabled)
        {
            if (string.IsNullOrWhiteSpace(request.TwoFactorCode))
            {
                return null;
            }
            await CheckSecondFactorAsync(user, request.TwoFactorCode, ct);
        }

        if (check == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = passwords.HashPassword(user, request.Password);
        }

        guard.Succeeded(address);
        var signedIn = StartSession(user, device);
        await db.SaveChangesAsync(ct);
        return signedIn;
    }

    public async Task<SignedIn> RefreshAsync(string? refreshToken, CancellationToken ct)
    {
        var expired = ApiException.Unauthorized("Your session has ended. Please sign in again.");
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            throw expired;
        }

        var oldHash = SecretHasher.Hash(refreshToken);
        var session = await db.UserSessions.AsNoTracking().Include(s => s.User!.Organization)
            .FirstOrDefaultAsync(s => s.RefreshToken == oldHash && !s.IsRevoked && s.ExpiresAt > Now, ct) ?? throw expired;

        // Each refresh token works once. If two requests bring the same one, only the first changes the row.
        var (token, hash, expiresAt) = tokens.CreateRefreshToken();
        var changed = await db.UserSessions
            .Where(s => s.Id == session.Id && s.RefreshToken == oldHash && !s.IsRevoked)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RefreshToken, hash).SetProperty(x => x.ExpiresAt, expiresAt), ct);
        if (changed == 0)
        {
            throw expired;
        }

        var (access, accessExpiresAt) = tokens.CreateAccessToken(session.User!, session.Id);
        return new SignedIn(session.User!, access, accessExpiresAt, token, expiresAt);
    }

    public async Task LogoutAsync(string? refreshToken, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(refreshToken))
        {
            var hash = SecretHasher.Hash(refreshToken);
            await db.UserSessions.Where(s => s.RefreshToken == hash).ExecuteUpdateAsync(s => s.SetProperty(x => x.IsRevoked, true), ct);
        }
    }

    public async Task ForgotPasswordAsync(string emailAddress, CancellationToken ct)
    {
        var address = NormalizeEmail(emailAddress);
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Email == address, ct);
        if (user is null)
        {
            return;
        }

        var token = SecretHasher.NewToken();
        var (hash, expiresAt) = (SecretHasher.Hash(token), Now + ResetLifetime);

        // At most one email every two minutes, so nobody can fill someone's inbox.
        var oldest = expiresAt.AddMinutes(-2);
        var changed = await db.Users
            .Where(u => u.Id == user.Id && (u.PasswordResetExpiresAt == null || u.PasswordResetExpiresAt < oldest))
            .ExecuteUpdateAsync(s => s
                .SetProperty(u => u.PasswordResetToken, hash)
                .SetProperty(u => u.PasswordResetExpiresAt, expiresAt), ct);
        if (changed == 1)
        {
            email.Send(messages.ResetPassword(user.Email, token)); // the saved address, not the typed one
        }
    }

    /// <summary>Changes the password and signs the user out everywhere. 2FA stays on.</summary>
    public async Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct)
    {
        var expired = ApiException.BadRequest("This link has expired or was already used. Ask for a new one.");
        var hash = SecretHasher.Hash(request.Token.Trim());
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.PasswordResetToken == hash && u.PasswordResetExpiresAt > Now, ct)
            ?? throw expired;

        var passwordHash = passwords.HashPassword(user, request.Password);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // the token is in the condition: of two requests with the same link only one gets through
        var changed = await db.Users.Where(u => u.Id == user.Id && u.PasswordResetToken == hash)
            .ExecuteUpdateAsync(s => s
                .SetProperty(u => u.PasswordHash, passwordHash)
                .SetProperty(u => u.PasswordResetToken, (string?)null)
                .SetProperty(u => u.PasswordResetExpiresAt, (DateTime?)null), ct);
        if (changed == 0)
        {
            throw expired;
        }
        await db.UserSessions.Where(s => s.UserId == user.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.IsRevoked, true), ct);
        await transaction.CommitAsync(ct);
        guard.Succeeded(user.Email);
        logger.LogInformation("Password of user {UserId} was reset", user.Id);
    }

    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    private async Task CheckSecondFactorAsync(User user, string code, CancellationToken ct)
    {
        var (lastStep, recoveryCodes) = (user.TwoFactorLastStep, user.TwoFactorRecoveryCodes);
        if (twoFactor.VerifyCode(user, code) || twoFactor.UseRecoveryCode(user, code))
        {
            // Mark the code as used only if nobody used one since we read the user: a code works once.
            var used = await db.Users
                .Where(u => u.Id == user.Id && u.TwoFactorLastStep == lastStep && u.TwoFactorRecoveryCodes == recoveryCodes)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(u => u.TwoFactorLastStep, user.TwoFactorLastStep)
                    .SetProperty(u => u.TwoFactorRecoveryCodes, user.TwoFactorRecoveryCodes), ct);
            if (used == 1)
            {
                return;
            }
        }

        guard.Failed(user.Email);
        logger.LogWarning("Wrong two-factor code for user {UserId}", user.Id);
        throw ApiException.Unauthorized("The code is not correct.");
    }

    private User NewUser(Organization organization, string fullName, string email, string password, UserRole role)
    {
        var user = new User
        {
            OrganizationId = organization.Id,
            Organization = organization,
            FullName = fullName.Trim(),
            Email = NormalizeEmail(email),
            Role = role,
            CreatedAt = Now
        };
        user.PasswordHash = passwords.HashPassword(user, password);
        return user;
    }

    private async Task<SignedIn> SaveNewUserAsync(User user, Device device, CancellationToken ct)
    {
        db.Users.Add(user);
        var signedIn = StartSession(user, device);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsDuplicate())
        {
            throw ApiException.Conflict("An account with this email already exists.");
        }
        return signedIn;
    }

    private SignedIn StartSession(User user, Device device)
    {
        var (token, hash, expiresAt) = tokens.CreateRefreshToken();
        var session = new UserSession
        {
            UserId = user.Id,
            RefreshToken = hash,
            DeviceInfo = device.Name is { Length: > 255 } name ? name[..255] : device.Name,
            IpAddress = device.IpAddress,
            ExpiresAt = expiresAt,
            CreatedAt = Now
        };
        db.UserSessions.Add(session);

        var (access, accessExpiresAt) = tokens.CreateAccessToken(user, session.Id);
        return new SignedIn(user, access, accessExpiresAt, token, expiresAt);
    }
}
