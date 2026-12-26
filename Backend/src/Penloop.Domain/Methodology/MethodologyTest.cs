namespace Penloop.Domain.Methodology;

/// <summary>One test in a methodology version. Workers report findings against its TestId.</summary>
public class MethodologyTest
{
    public const int TextMaxLength = 4000;

    private MethodologyTest() { }

    public Guid Id { get; private set; }
    public Guid VersionId { get; private set; }

    /// <summary>Stable code such as "DNC-INJ-001", unique inside a version.</summary>
    public string TestId { get; private set; } = null!;

    public string Name { get; private set; } = null!;
    public string Category { get; private set; } = null!;
    public string? OwaspMapping { get; private set; }

    /// <summary>When the test applies (e.g. "only if a login form is found").</summary>
    public string? Conditions { get; private set; }

    public string? EvidenceRequirements { get; private set; }

    /// <summary>Basic tests run in every profile; Advanced-only tests need the Advanced profile.</summary>
    public bool AdvancedOnly { get; private set; }

    public static MethodologyTest Define(
        MethodologyVersion version, string testId, string name, string category,
        string? owaspMapping, string? conditions, string? evidenceRequirements, bool advancedOnly)
    {
        version.EnsureEditable();
        var test = new MethodologyTest { Id = Guid.CreateVersion7(), VersionId = version.Id };
        test.Set(testId, name, category, owaspMapping, conditions, evidenceRequirements, advancedOnly);
        return test;
    }

    /// <summary>Copy into a new draft, so a new version starts from the previous one.</summary>
    public MethodologyTest CopyTo(MethodologyVersion draft) =>
        Define(draft, TestId, Name, Category, OwaspMapping, Conditions, EvidenceRequirements, AdvancedOnly);

    public void Update(
        MethodologyVersion version, string testId, string name, string category,
        string? owaspMapping, string? conditions, string? evidenceRequirements, bool advancedOnly)
    {
        version.EnsureEditable();
        Set(testId, name, category, owaspMapping, conditions, evidenceRequirements, advancedOnly);
    }

    private void Set(string testId, string name, string category, string? owaspMapping, string? conditions, string? evidenceRequirements, bool advancedOnly)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(testId);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(category);
        TestId = testId.Trim().ToUpperInvariant();
        Name = name.Trim();
        Category = category.Trim();
        OwaspMapping = Clean(owaspMapping);
        Conditions = Clean(conditions);
        EvidenceRequirements = Clean(evidenceRequirements);
        AdvancedOnly = advancedOnly;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
