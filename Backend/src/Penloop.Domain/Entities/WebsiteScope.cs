using Penloop.Domain.Enums;

namespace Penloop.Domain.Entities;

public class WebsiteScope
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WebsiteId { get; set; }

    /// <summary>One pattern per line, checked by <see cref="Rules.ScopePattern"/>.</summary>
    public required string IncludedPaths { get; set; }

    public string? ExcludedPaths { get; set; }
    public TestLevel TestLevel { get; set; } = TestLevel.Standard;
    public DateTime AuthorizationExpiresAt { get; set; }
    public bool IsAuthorized { get; set; }
    public DateTime UpdatedAt { get; set; }

    public Website? Website { get; set; }

    public bool IsValid(DateTime now) => IsAuthorized && AuthorizationExpiresAt > now;

    public IReadOnlyList<string> Included => Lines(IncludedPaths);

    public IReadOnlyList<string> Excluded => Lines(ExcludedPaths);

    private static string[] Lines(string? text) =>
        (text ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
