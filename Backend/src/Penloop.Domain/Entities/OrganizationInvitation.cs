using Penloop.Domain.Enums;

namespace Penloop.Domain.Entities;

public class OrganizationInvitation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrganizationId { get; set; }
    public required string Email { get; set; }
    public UserRole Role { get; set; } = UserRole.Viewer;

    /// <summary>SHA-256 of the token. The token itself is shown once, to whoever sent the invitation.</summary>
    public required string Token { get; set; }

    public InvitationStatus Status { get; set; } = InvitationStatus.Pending;
    public DateTime ExpiresAt { get; set; }
    public DateTime CreatedAt { get; set; }

    public Organization? Organization { get; set; }
}
