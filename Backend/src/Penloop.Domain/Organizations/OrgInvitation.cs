using Penloop.Domain.Common;

namespace Penloop.Domain.Organizations;

/// <summary>
/// An invitation to join an organization. The link carries a random token; only its SHA-256 is stored,
/// like the refresh tokens, so a copy of the database can't be used to accept invitations.
/// </summary>
public class OrgInvitation
{
    private OrgInvitation() { }

    public Guid Id { get; private set; }
    public Guid OrgId { get; private set; }
    public string Email { get; private set; } = null!;
    public OrgRole Role { get; private set; }
    public string TokenHash { get; private set; } = null!;
    public Guid InvitedBy { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? AcceptedAt { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }

    public bool IsPending(DateTimeOffset now) => AcceptedAt is null && RevokedAt is null && ExpiresAt > now;

    public static OrgInvitation Create(Guid orgId, string email, OrgRole role, string tokenHash, Guid invitedBy, DateTimeOffset now, TimeSpan lifetime)
    {
        if (role == OrgRole.Owner)
        {
            throw new DomainRuleException("invite_owner", "An organization has one owner; invite as admin or member.");
        }

        return new OrgInvitation
        {
            Id = Guid.CreateVersion7(),
            OrgId = orgId,
            Email = email.Trim().ToLowerInvariant(),
            Role = role,
            TokenHash = tokenHash,
            InvitedBy = invitedBy,
            CreatedAt = now,
            ExpiresAt = now.Add(lifetime)
        };
    }

    public void Accept(DateTimeOffset now)
    {
        if (!IsPending(now))
        {
            throw new DomainRuleException("invitation_not_pending", "This invitation was used, revoked or has expired.");
        }
        AcceptedAt = now;
    }

    public void Revoke(DateTimeOffset now) => RevokedAt ??= now;
}
