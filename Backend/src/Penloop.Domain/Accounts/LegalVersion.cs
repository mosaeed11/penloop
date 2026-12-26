namespace Penloop.Domain.Accounts;

/// <summary>A published version of the terms the client has to accept.</summary>
public class LegalVersion
{
    private LegalVersion() { }

    public Guid Id { get; private set; }
    public string Version { get; private set; } = null!;
    public DateTimeOffset PublishedAt { get; private set; }

    public static LegalVersion Publish(string version, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        return new LegalVersion { Id = Guid.CreateVersion7(), Version = version.Trim(), PublishedAt = now };
    }
}
