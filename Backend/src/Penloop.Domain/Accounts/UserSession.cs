namespace Penloop.Domain.Accounts;

/// <summary>
/// One signed-in device. The JWT carries this Id as the "sid" claim,
/// so revoking the row logs that device out.
/// </summary>
public class UserSession
{
    private UserSession() { }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }

    // SHA-256 of the refresh token, hex. The raw token is never stored.
    public string RefreshTokenHash { get; private set; } = null!;

    public string? UserAgent { get; private set; }
    public string? IpAddress { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset LastUsedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && ExpiresAt > now;

    public static UserSession Start(
        Guid userId,
        string refreshTokenHash,
        string? userAgent,
        string? ipAddress,
        DateTimeOffset now,
        TimeSpan lifetime)
    {
        return new UserSession
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            RefreshTokenHash = refreshTokenHash,
            UserAgent = userAgent,
            IpAddress = ipAddress,
            CreatedAt = now,
            LastUsedAt = now,
            ExpiresAt = now.Add(lifetime)
        };
    }

    /// <summary>Swaps in the new token hash and gives back the old one, so the caller can remember it as used.</summary>
    public string Rotate(string newRefreshTokenHash, DateTimeOffset now)
    {
        var previous = RefreshTokenHash;
        RefreshTokenHash = newRefreshTokenHash;
        LastUsedAt = now;
        return previous;
    }

    public void Revoke(DateTimeOffset now) => RevokedAt ??= now;
}
