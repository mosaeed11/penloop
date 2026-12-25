using System.Net;
using System.Security.Cryptography;
using System.Text;
using DnC.Application.Common;
using DnC.Application.Organizations;
using DnC.Domain.Accounts;
using DnC.Domain.Organizations;
using DnC.Infrastructure.Audit;
using DnC.Infrastructure.Auth;
using DnC.Infrastructure.Identity;
using DnC.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DnC.Infrastructure.Organizations;

/// <summary>
/// The organization's team: members, their roles, and invitations. One organization per account
/// for now (TBD), so an invitation is for someone who has no organization: accepting it creates their
/// account, or, if they have one already (they left another team), they sign in and join with it.
/// </summary>
public sealed class OrganizationService(
    AppDbContext db,
    TenantContext tenant,
    ICurrentUser current,
    UserManager<ApplicationUser> users,
    AuditTrail audit,
    IEmailSender email,
    IOptions<FrontendOptions> frontend,
    TimeProvider clock,
    ILogger<OrganizationService> logger) : IOrganizationService
{
    private static readonly TimeSpan InvitationLifetime = TimeSpan.FromDays(7);

    public async Task<IReadOnlyList<MemberView>> MembersAsync(CancellationToken ct)
    {
        var me = tenant.RequiredUserId;
        return await (
                from m in db.OrgMembers.AsNoTracking()
                join u in db.Users.AsNoTracking() on m.UserId equals u.Id
                where m.OrgId == tenant.RequiredOrgId
                orderby m.JoinedAt
                select new MemberView(m.UserId, u.FullName, u.Email!, m.Role, m.JoinedAt, m.UserId == me))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<InvitationView>> InvitationsAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        return await (
                from i in db.OrgInvitations.AsNoTracking()
                join u in db.Users.AsNoTracking() on i.InvitedBy equals u.Id
                where i.OrgId == tenant.RequiredOrgId && i.AcceptedAt == null && i.RevokedAt == null && i.ExpiresAt > now
                orderby i.CreatedAt descending
                select new InvitationView(i.Id, i.Email, i.Role, u.FullName, i.CreatedAt, i.ExpiresAt))
            .ToListAsync(ct);
    }

    public async Task<Result<InvitationView>> InviteAsync(InviteMemberRequest request, CancellationToken ct)
    {
        var emailAddress = request.Email.Trim().ToLowerInvariant();
        var existing = await users.FindByEmailAsync(emailAddress);
        if (existing is not null && await db.OrgMembers.AnyAsync(m => m.UserId == existing.Id, ct))
        {
            // An account without an organization gets the same answer as an unknown email. This one is said only to managers of an organization, who could find it out by trying anyway.
            return Error.Conflict("email_registered", "This email already has an account. For now an account belongs to one organization.");
        }

        var now = clock.GetUtcNow();
        var orgId = tenant.RequiredOrgId;

        // inviting again replaces the open invitation (a new link, a new week)
        foreach (var open in await db.OrgInvitations.Where(i => i.OrgId == orgId && i.Email == emailAddress && i.AcceptedAt == null && i.RevokedAt == null).ToListAsync(ct))
        {
            open.Revoke(now);
        }
        await db.SaveChangesAsync(ct);

        var token = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var invitation = OrgInvitation.Create(orgId, emailAddress, request.Role, Hash(token), tenant.RequiredUserId, now, InvitationLifetime);
        db.OrgInvitations.Add(invitation);
        audit.Add("org.member_invited", "org_invitation", invitation.Id, orgId, new { email = emailAddress, role = request.Role.ToString() });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsDuplicateKey())
        {
            // another manager invited the same person at the same moment
            return Error.Conflict("invitation_pending", "An invitation for this email was just sent.");
        }

        var organization = await db.Organizations.AsNoTracking().Where(o => o.Id == orgId).Select(o => o.Name).FirstAsync(ct);
        var inviter = await db.Users.AsNoTracking().Where(u => u.Id == tenant.RequiredUserId).Select(u => u.FullName).FirstAsync(ct);
        var link = $"{frontend.Value.BaseUrl.TrimEnd('/')}/join?token={Uri.EscapeDataString(token)}";
        try
        {
            await email.SendAsync(emailAddress, $"{inviter} invited you to {organization}",
                $"<p>{WebUtility.HtmlEncode(inviter)} invited you to join <b>{WebUtility.HtmlEncode(organization)}</b> on Divide And Conquer " +
                $"as {request.Role.ToString().ToLowerInvariant()}.</p><p><a href=\"{link}\">Accept the invitation</a>. The link works for 7 days.</p>",
                ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The invitation stands; the manager can send it again from the list.
            logger.LogError(ex, "Sending invitation {InvitationId} failed", invitation.Id);
        }

        return new InvitationView(invitation.Id, invitation.Email, invitation.Role, inviter, invitation.CreatedAt, invitation.ExpiresAt);
    }

    public async Task<Result> RevokeInvitationAsync(Guid invitationId, CancellationToken ct)
    {
        var invitation = await db.OrgInvitations.FirstOrDefaultAsync(i => i.Id == invitationId && i.OrgId == tenant.RequiredOrgId, ct);
        if (invitation is null)
        {
            return Error.NotFound("Invitation");
        }
        if (invitation.AcceptedAt is not null)
        {
            return Error.Conflict("invitation_accepted", "This invitation was already accepted. Remove the member instead.");
        }

        invitation.Revoke(clock.GetUtcNow());
        audit.Add("org.invitation_revoked", "org_invitation", invitation.Id, invitation.OrgId, new { invitation.Email });
        await db.SaveChangesAsync(ct);
        return Result.Success;
    }

    public async Task<Result<MemberView>> ChangeRoleAsync(Guid userId, ChangeMemberRoleRequest request, CancellationToken ct)
    {
        var member = await db.OrgMembers.FirstOrDefaultAsync(m => m.OrgId == tenant.RequiredOrgId && m.UserId == userId, ct);
        if (member is null)
        {
            return Error.NotFound("Member");
        }
        if (userId == tenant.RequiredUserId)
        {
            return Error.Conflict("cannot_change_own_role", "Ask another manager to change your role.");
        }

        var before = member.Role;
        member.ChangeRole(request.Role); // the owner can't be changed (409 member_owner)
        audit.Add("org.member_role_changed", "user", userId, member.OrgId, new { from = before.ToString(), to = request.Role.ToString() });
        await db.SaveChangesAsync(ct);

        // takes effect on the member's next request: the role is read from the database every time
        return (await MembersAsync(ct)).First(m => m.UserId == userId);
    }

    public async Task<Result> RemoveMemberAsync(Guid userId, CancellationToken ct)
    {
        var member = await db.OrgMembers.FirstOrDefaultAsync(m => m.OrgId == tenant.RequiredOrgId && m.UserId == userId, ct);
        if (member is null)
        {
            return Error.NotFound("Member");
        }
        if (member.Role == OrgRole.Owner)
        {
            return Error.Conflict("cannot_remove_owner", "The owner can't be removed from the organization.");
        }

        // a member may leave; removing someone else needs a manager
        if (userId != tenant.RequiredUserId && !tenant.CanManage)
        {
            return Error.Forbidden("managers_only", "Only the owner or an admin can remove members.");
        }

        db.OrgMembers.Remove(member);
        var now = clock.GetUtcNow();
        foreach (var session in await db.UserSessions.Where(s => s.UserId == userId && s.RevokedAt == null).ToListAsync(ct))
        {
            session.Revoke(now);
        }
        audit.Add(userId == tenant.RequiredUserId ? "org.member_left" : "org.member_removed", "user", userId, member.OrgId);
        await db.SaveChangesAsync(ct);
        return Result.Success;
    }

    public async Task<Result<InvitationPreview>> PreviewAsync(string token, CancellationToken ct)
    {
        var hash = Hash(token);
        var now = clock.GetUtcNow();
        var preview = await (
                from i in db.OrgInvitations.AsNoTracking()
                join o in db.Organizations.AsNoTracking() on i.OrgId equals o.Id
                where i.TokenHash == hash && i.AcceptedAt == null && i.RevokedAt == null && i.ExpiresAt > now
                select new InvitationPreview(o.Name, i.Email, i.Role, i.ExpiresAt))
            .FirstOrDefaultAsync(ct);
        return preview is null ? NotUsable() : preview;
    }

    public async Task<Result<AcceptInvitationResponse>> AcceptAsync(AcceptInvitationRequest request, string? ipAddress, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var hash = Hash(request.Token);
        var invitation = await db.OrgInvitations.FirstOrDefaultAsync(i => i.TokenHash == hash, ct);
        if (invitation is null || !invitation.IsPending(now))
        {
            return NotUsable();
        }

        var legal = await db.LegalVersions.AsNoTracking().OrderByDescending(v => v.PublishedAt).FirstOrDefaultAsync(ct);
        if (legal is null || legal.Version != request.LegalVersion.Trim())
        {
            return Error.Validation("legalVersion", "The terms you accepted are not the current version. Reload the page and accept them again.");
        }
        if (await users.FindByEmailAsync(invitation.Email) is not null)
        {
            return Error.Conflict("email_registered", "This email already has an account. Sign in instead.");
        }

        // UserManager saves through the same context: one transaction for user, membership, acceptance and invitation
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var user = new ApplicationUser
        {
            UserName = invitation.Email,
            Email = invitation.Email,
            EmailConfirmed = true, // the link reached this inbox
            FullName = request.FullName.Trim(),
            CreatedAt = now
        };

        IdentityResult created;
        try
        {
            created = await users.CreateAsync(user, request.Password);
        }
        catch (DbUpdateException ex) when (ex.IsDuplicateKey())
        {
            return Error.Conflict("email_registered", "This email already has an account. Sign in instead.");
        }
        if (!created.Succeeded)
        {
            return created.Errors.Any(e => e.Code is "DuplicateEmail" or "DuplicateUserName")
                ? Error.Conflict("email_registered", "This email already has an account. Sign in instead.")
                : Error.Validation("password", string.Join(" ", created.Errors.Select(e => e.Description)));
        }

        invitation.Accept(now);
        db.OrgMembers.Add(OrgMember.Join(invitation.OrgId, user.Id, invitation.Role, now));
        db.UserLegalAcceptances.Add(UserLegalAcceptance.Accept(user.Id, legal.Id, ipAddress, now));
        audit.AddForSystem("org.invitation_accepted", "org_invitation", invitation.Id, invitation.OrgId, new { userId = user.Id });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return new AcceptInvitationResponse(user.Id, invitation.OrgId);
    }

    /// <summary>
    /// Two proofs are needed: the token (it reached the inbox) and a signed-in session of that same account.
    /// The link alone never touches an existing account, its password included.
    /// </summary>
    public async Task<Result<AcceptInvitationResponse>> JoinWithAccountAsync(JoinWithAccountRequest request, CancellationToken ct)
    {
        var userId = current.UserId ?? throw new InvalidOperationException("No signed-in user.");
        var now = clock.GetUtcNow();
        var hash = Hash(request.Token);
        var invitation = await db.OrgInvitations.FirstOrDefaultAsync(i => i.TokenHash == hash, ct);
        if (invitation is null || !invitation.IsPending(now))
        {
            return NotUsable();
        }

        var user = await db.Users.FirstAsync(u => u.Id == userId, ct);
        if (!string.Equals(user.Email, invitation.Email, StringComparison.OrdinalIgnoreCase))
        {
            return Error.Forbidden("invitation_for_another_account", "This invitation was sent to a different email. Sign in with that account.");
        }
        if (await db.OrgMembers.AnyAsync(m => m.UserId == userId, ct))
        {
            return AlreadyInOrganization();
        }

        var legal = await db.LegalVersions.AsNoTracking().OrderByDescending(v => v.PublishedAt).FirstOrDefaultAsync(ct);
        if (legal is null || legal.Version != request.LegalVersion.Trim())
        {
            return Error.Validation("legalVersion", "The terms you accepted are not the current version. Reload the page and accept them again.");
        }
        if (!await db.UserLegalAcceptances.AnyAsync(a => a.UserId == userId && a.LegalVersionId == legal.Id, ct))
        {
            db.UserLegalAcceptances.Add(UserLegalAcceptance.Accept(userId, legal.Id, current.IpAddress, now));
        }

        invitation.Accept(now);
        user.EmailConfirmed = true; // the link reached this inbox
        db.OrgMembers.Add(OrgMember.Join(invitation.OrgId, userId, invitation.Role, now));
        audit.Add("org.invitation_accepted", "org_invitation", invitation.Id, invitation.OrgId, new { userId, existingAccount = true });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsDuplicateKey())
        {
            // two invitations accepted at the same moment: the unique index let one through
            return AlreadyInOrganization();
        }

        return new AcceptInvitationResponse(userId, invitation.OrgId);
    }

    private static Error AlreadyInOrganization() =>
        Error.Conflict("already_in_organization", "Your account already belongs to an organization.");

    /// <summary>Used, revoked, expired or never existed: one answer, so links can't be probed.</summary>
    private static Error NotUsable() =>
        Error.NotFound("Invitation") with { Message = "This invitation link is no longer valid. Ask for a new one." };

    private static string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token.Trim())));
}
