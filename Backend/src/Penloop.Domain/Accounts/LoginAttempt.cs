namespace Penloop.Domain.Accounts;

public class LoginAttempt
{
    private LoginAttempt() { }

    public long Id { get; private set; }
    public string Email { get; private set; } = null!;
    public string? IpAddress { get; private set; }
    public bool Succeeded { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public static LoginAttempt Record(string email, string? ipAddress, bool succeeded, DateTimeOffset now) =>
        new()
        {
            Email = email.Trim().ToLowerInvariant(),
            IpAddress = ipAddress,
            Succeeded = succeeded,
            CreatedAt = now
        };
}
