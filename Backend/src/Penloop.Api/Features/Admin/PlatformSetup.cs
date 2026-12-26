using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Penloop.Api.Features.Auth;
using Penloop.Domain.Accounts;
using Penloop.Infrastructure.Audit;
using Penloop.Infrastructure.Common;
using Penloop.Infrastructure.Identity;
using Penloop.Infrastructure.Persistence;

namespace Penloop.Api.Features.Admin;

/// <summary>
/// The two things a new production database needs before anyone can use it: a published terms version and
/// the first platform admin. Both run from the server's command line (see SetupCommands), never over HTTP,
/// so whoever runs them already has the server and the connection string.
/// </summary>
public sealed class PlatformSetup(
    AppDbContext db,
    UserManager<ApplicationUser> users,
    AuditTrail audit,
    IOptions<FrontendOptions> frontend,
    TimeProvider clock)
{
    /// <summary>
    /// Creates the first admin without a password and returns the link that sets one. There is no default
    /// password to forget about. Once an admin exists this refuses: the next ones are made in the admin panel.
    /// </summary>
    public async Task<Result<string>> CreateFirstAdminAsync(string email, string fullName, CancellationToken ct)
    {
        email = email.Trim();
        if (!new EmailAddressAttribute().IsValid(email) || email.Length > 256)
        {
            return Error.Validation("email", "This is not a valid email address.");
        }
        if (string.IsNullOrWhiteSpace(fullName) || fullName.Trim().Length > 200)
        {
            return Error.Validation("name", "A name is required, up to 200 characters.");
        }

        var roleId = await db.Roles.Where(r => r.Name == ApplicationRole.PlatformAdmin).Select(r => r.Id).SingleAsync(ct);
        if (await db.UserRoles.AnyAsync(r => r.RoleId == roleId, ct))
        {
            return Error.Conflict("admin_exists", "A platform admin already exists. Add more from the admin panel.");
        }
        // Not promoted silently: anyone could have registered this address before the setup ran.
        if (await users.FindByEmailAsync(email) is not null)
        {
            return Error.Conflict("email_registered", "This email already has an account. Use another one.");
        }

        var user = new ApplicationUser { UserName = email, Email = email, FullName = fullName.Trim(), CreatedAt = clock.GetUtcNow() };
        db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = user.Id, RoleId = roleId });
        audit.AddForSystem("platform.first_admin_created", "user", user.Id, null);
        // CreateAsync saves this same context, so the user, the role and the audit row go in together or not at all
        var created = await users.CreateAsync(user);
        return created.Succeeded
            ? await PasswordLinkAsync(user)
            : Error.Validation("email", string.Join(" ", created.Errors.Select(e => e.Description)));
    }

    /// <summary>
    /// A new link when the first one expired before it was used. Works only while the admin has no
    /// password; after that, forgot-password is the way.
    /// </summary>
    public async Task<Result<string>> NewFirstAdminLinkAsync(string email, CancellationToken ct)
    {
        var user = await users.FindByEmailAsync(email.Trim());
        if (user is null || user.PasswordHash is not null || !await users.IsInRoleAsync(user, ApplicationRole.PlatformAdmin))
        {
            return Error.Conflict("no_pending_admin", "No platform admin with this email is waiting to set a password.");
        }

        audit.AddForSystem("platform.first_admin_link_renewed", "user", user.Id, null);
        await db.SaveChangesAsync(ct);
        return await PasswordLinkAsync(user);
    }

    /// <summary>Registration and scan authorizations use the newest published version from here on.</summary>
    public async Task<Result<string>> PublishLegalAsync(string version, CancellationToken ct)
    {
        version = version.Trim();
        if (version.Length is 0 or > 20)
        {
            return Error.Validation("version", "The version is required, up to 20 characters.");
        }
        if (await db.LegalVersions.AnyAsync(v => v.Version == version, ct))
        {
            return Error.Conflict("legal_version_exists", $"Version {version} is already published.");
        }

        var legal = LegalVersion.Publish(version, clock.GetUtcNow());
        db.LegalVersions.Add(legal);
        audit.AddForSystem("legal.published", "legal_version", legal.Id, null, new { version });
        await db.SaveChangesAsync(ct);
        return version;
    }

    private async Task<string> PasswordLinkAsync(ApplicationUser user)
    {
        var token = await users.GeneratePasswordResetTokenAsync(user);
        return $"{frontend.Value.BaseUrl.TrimEnd('/')}/reset-password?uid={user.Id}&token={Uri.EscapeDataString(token)}";
    }
}
