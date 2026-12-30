using Microsoft.EntityFrameworkCore;
using Penloop.Api.Common;
using Penloop.Api.Features.Auth;
using Penloop.Domain.Entities;
using Penloop.Domain.Enums;
using Penloop.Infrastructure.Email;
using Penloop.Infrastructure.Persistence;
using Penloop.Infrastructure.Security;

namespace Penloop.Api.Features.Account;

public sealed class OrganizationService(
    PenloopDbContext db, CurrentUser user, IEmailSender email, EmailMessages messages, TimeProvider clock,
    ILogger<OrganizationService> logger)
{
    private static readonly TimeSpan InvitationLifetime = TimeSpan.FromDays(7);

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<MembersResponse> MembersAsync(CancellationToken ct)
    {
        var organizationId = user.OrganizationId;
        var members = await db.Users.Where(u => u.OrganizationId == organizationId)
            .OrderBy(u => u.Role).ThenBy(u => u.FullName)
            .Select(u => new MemberResponse(u.Id, u.FullName, u.Email, u.Role, u.TwoFactorEnabled, u.CreatedAt))
            .ToListAsync(ct);
        var invitations = await db.OrganizationInvitations
            .Where(i => i.OrganizationId == organizationId && i.Status == InvitationStatus.Pending && i.ExpiresAt > Now)
            .OrderBy(i => i.Email)
            .Select(i => new InvitationResponse(i.Id, i.Email, i.Role, i.ExpiresAt))
            .ToListAsync(ct);
        return new MembersResponse(members, invitations);
    }

    /// <summary>The token goes only to the invited address, so accepting it proves who owns that address.</summary>
    public async Task<InvitationResponse> InviteAsync(InviteMemberRequest request, CancellationToken ct)
    {
        EnsureCanGive(request.Role);
        var address = AuthService.NormalizeEmail(request.Email);
        if (await db.Users.AnyAsync(u => u.Email == address, ct))
        {
            throw ApiException.Conflict("This email already has a PenLoop account.");
        }

        // A new invitation replaces the old one, so an old link stops working.
        var organizationId = user.OrganizationId;
        await db.OrganizationInvitations
            .Where(i => i.OrganizationId == organizationId && i.Email == address && i.Status == InvitationStatus.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.Status, InvitationStatus.Expired), ct);

        var token = SecretHasher.NewToken();
        var invitation = new OrganizationInvitation
        {
            OrganizationId = organizationId,
            Email = address,
            Role = request.Role,
            Token = SecretHasher.Hash(token),
            ExpiresAt = Now + InvitationLifetime,
            CreatedAt = Now
        };
        db.OrganizationInvitations.Add(invitation);
        await db.SaveChangesAsync(ct);

        var organization = await db.Organizations.Where(o => o.Id == organizationId).Select(o => o.Name).SingleAsync(ct);
        email.Send(messages.Invitation(address, organization, token));
        return new InvitationResponse(invitation.Id, address, invitation.Role, invitation.ExpiresAt);
    }

    public async Task CancelInvitationAsync(Guid id, CancellationToken ct)
    {
        var organizationId = user.OrganizationId;
        var cancelled = await db.OrganizationInvitations
            .Where(i => i.Id == id && i.OrganizationId == organizationId && i.Status == InvitationStatus.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.Status, InvitationStatus.Expired), ct);
        if (cancelled == 0)
        {
            throw ApiException.NotFound("The invitation");
        }
    }

    public async Task ChangeRoleAsync(Guid memberId, UserRole role, CancellationToken ct)
    {
        EnsureCanGive(role);
        var member = await FindMemberAsync(memberId, ct);
        member.Role = role;
        await db.SaveChangesAsync(ct);
        logger.LogInformation("User {UserId} changed the role of {MemberId} to {Role}", user.UserId, memberId, role);
    }

    /// <summary>Deletes the member's account and sessions. The scans and reviews of the organization stay.</summary>
    public async Task RemoveAsync(Guid memberId, CancellationToken ct)
    {
        var member = await FindMemberAsync(memberId, ct);
        await db.Users.Where(u => u.Id == member.Id).ExecuteDeleteAsync(ct);
        logger.LogInformation("User {UserId} removed member {MemberId}", user.UserId, memberId);
    }

    private async Task<User> FindMemberAsync(Guid id, CancellationToken ct)
    {
        var member = await db.Users.FirstOrDefaultAsync(u => u.Id == id && u.OrganizationId == user.OrganizationId, ct)
            ?? throw ApiException.NotFound("The member");
        if (member.Role == UserRole.Owner)
        {
            throw ApiException.Forbidden("The owner can't be changed or removed.");
        }
        if (member.Role == UserRole.Admin && user.Role != UserRole.Owner)
        {
            throw ApiException.Forbidden("Only the owner can change or remove an admin.");
        }
        return member;
    }

    private void EnsureCanGive(UserRole role)
    {
        if (role == UserRole.Owner)
        {
            throw ApiException.BadRequest("An organization has one owner.");
        }
        if (role == UserRole.Admin && user.Role != UserRole.Owner)
        {
            throw ApiException.Forbidden("Only the owner can make someone an admin.");
        }
    }
}
