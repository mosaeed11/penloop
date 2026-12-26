namespace Penloop.Domain.Accounts;

/// <summary>
/// A refresh token that was already exchanged for a new one.
/// Nobody should ever send it again, so if it shows up later, it was copied:
/// the session it belongs to gets revoked.
/// </summary>
public class UsedRefreshToken
{
    private UsedRefreshToken() { }

    // SHA-256 hex, same format as UserSession.RefreshTokenHash
    public string TokenHash { get; private set; } = null!;
    public Guid SessionId { get; private set; }
    public DateTimeOffset UsedAt { get; private set; }

    public static UsedRefreshToken Record(Guid sessionId, string tokenHash, DateTimeOffset now) =>
        new() { SessionId = sessionId, TokenHash = tokenHash, UsedAt = now };
}
