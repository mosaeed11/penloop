using Penloop.Domain.Enums;

namespace Penloop.Domain.Entities;

public class User
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrganizationId { get; set; }
    public required string FullName { get; set; }

    /// <summary>Always trimmed and lower case.</summary>
    public required string Email { get; set; }

    public string PasswordHash { get; set; } = "";
    public UserRole Role { get; set; } = UserRole.Owner;

    public bool TwoFactorEnabled { get; set; }

    /// <summary>Encrypted. Set but not enabled means the setup was started and not confirmed yet.</summary>
    public string? TwoFactorSecret { get; set; }

    /// <summary>The time step of the last accepted code, so the same code can't be used twice.</summary>
    public long? TwoFactorLastStep { get; set; }

    /// <summary>JSON list of SHA-256 hashes. A code is removed when it is used.</summary>
    public string? TwoFactorRecoveryCodes { get; set; }

    /// <summary>SHA-256 of the token in the "forgot password" email. Null when there is none.</summary>
    public string? PasswordResetToken { get; set; }

    public DateTime? PasswordResetExpiresAt { get; set; }

    /// <summary>A PenLoop expert, who answers the review requests of every client. No route can set it.</summary>
    public bool IsExpert { get; set; }

    public DateTime CreatedAt { get; set; }

    public Organization? Organization { get; set; }
}
