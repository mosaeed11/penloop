using Penloop.Domain.Common;

namespace Penloop.Domain.Methodology;

public enum MethodologyStatus
{
    Draft,
    Released
}

/// <summary>
/// A version of the testing methodology (v1.0, v1.5, ...). Built as a draft, then released.
/// A released version never changes: every scan records the version it ran, so its results
/// can always be explained by exactly the tests that existed then.
/// </summary>
public class MethodologyVersion
{
    private MethodologyVersion() { }

    public Guid Id { get; private set; }
    public string Version { get; private set; } = null!;
    public string? Changelog { get; private set; }
    public MethodologyStatus Status { get; private set; }
    public Guid? CreatedBy { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ReleasedAt { get; private set; }

    public bool IsReleased => Status == MethodologyStatus.Released;

    public static MethodologyVersion Draft(string version, string? changelog, Guid? createdBy, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        return new MethodologyVersion
        {
            Id = Guid.CreateVersion7(),
            Version = version.Trim(),
            Changelog = string.IsNullOrWhiteSpace(changelog) ? null : changelog.Trim(),
            Status = MethodologyStatus.Draft,
            CreatedBy = createdBy,
            CreatedAt = now
        };
    }

    public void EnsureEditable()
    {
        if (IsReleased)
        {
            throw new DomainRuleException("methodology_released",
                $"Version {Version} is released and can't change. Create a new version instead.");
        }
    }

    public void Release(int testCount, DateTimeOffset now)
    {
        EnsureEditable();
        if (testCount == 0)
        {
            throw new DomainRuleException("methodology_empty", "A version needs at least one test before it is released.");
        }
        Status = MethodologyStatus.Released;
        ReleasedAt = now;
    }
}
