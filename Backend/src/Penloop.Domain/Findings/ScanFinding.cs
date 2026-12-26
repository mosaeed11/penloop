using Penloop.Domain.Common;

namespace Penloop.Domain.Findings;

/// <summary>
/// A finding as one scan saw it: severity, text, masked evidence, and how it changed since the
/// previous scan. A "Fixed" row means it was in the previous scan and is gone from this one.
/// </summary>
public class ScanFinding : IOrgOwned
{
    public const int TitleMaxLength = 300;
    public const int TextMaxLength = 8000;

    private ScanFinding() { }

    public Guid Id { get; private set; }
    public Guid OrgId { get; private set; }
    public Guid ScanId { get; private set; }
    public Guid FindingId { get; private set; }

    /// <summary>Null while the scan runs; set once when it completes.</summary>
    public FindingStatus? Status { get; private set; }

    public Severity Severity { get; private set; }
    public string Title { get; private set; } = null!;
    public string? Description { get; private set; }
    public string? Impact { get; private set; }
    public string? Remediation { get; private set; }
    public string? HttpMethod { get; private set; }
    public Evidence? Evidence { get; private set; }
    public FindingSource Source { get; private set; }
    public Guid? AddedByExpertId { get; private set; }
    public DateTimeOffset DetectedAt { get; private set; }

    public ValidationStatus ValidationStatus { get; private set; }
    public string? ValidationNote { get; private set; }
    public Guid? ValidatedBy { get; private set; }
    public DateTimeOffset? ValidatedAt { get; private set; }

    /// <summary>
    /// Copied from the previous scan because this scan did not test its place again: the worker got no real answer
    /// there (or the page is gone), its test is not in this scan's methodology or profile, its host is outside
    /// this scan's scope, or an expert found it by hand.
    /// Missing from such a scan says nothing about whether it was fixed, so it stays open.
    /// </summary>
    public bool NotRetested { get; private set; }

    public bool IsPresent => Status != FindingStatus.Fixed;

    public static ScanFinding Detected(
        Finding finding, Guid scanId, Severity severity, string title, string? description, string? impact,
        string? remediation, string? httpMethod, Evidence? evidence, FindingSource source, Guid? expertId, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        return new ScanFinding
        {
            Id = Guid.CreateVersion7(),
            OrgId = finding.OrgId,
            ScanId = scanId,
            FindingId = finding.Id,
            Severity = severity,
            Title = Clip(title.Trim(), TitleMaxLength)!,
            Description = Clip(description, TextMaxLength),
            Impact = Clip(impact, TextMaxLength),
            Remediation = Clip(remediation, TextMaxLength),
            HttpMethod = httpMethod?.Trim().ToUpperInvariant() is { Length: > 0 and <= 10 } m ? m : null,
            Evidence = evidence?.Masked(),
            Source = source,
            AddedByExpertId = expertId,
            DetectedAt = now,
            // what an expert writes up by hand is confirmed by definition
            ValidationStatus = source == FindingSource.Manual ? ValidationStatus.Confirmed : ValidationStatus.Pending,
            ValidatedBy = source == FindingSource.Manual ? expertId : null,
            ValidatedAt = source == FindingSource.Manual ? now : null
        };
    }

    /// <summary>A row in the new scan for something the previous scan found and this one did not.</summary>
    public static ScanFinding FixedIn(Guid scanId, ScanFinding previous, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(),
        OrgId = previous.OrgId,
        ScanId = scanId,
        FindingId = previous.FindingId,
        Status = FindingStatus.Fixed,
        Severity = previous.Severity,
        Title = previous.Title,
        Description = previous.Description,
        Impact = previous.Impact,
        Remediation = previous.Remediation,
        HttpMethod = previous.HttpMethod,
        Source = previous.Source,
        DetectedAt = now,
        ValidationStatus = ValidationStatus.Pending
    };

    /// <summary>The previous scan's row, kept open in a scan that did not retest it.</summary>
    public static ScanFinding CarriedForward(Guid scanId, ScanFinding previous, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(),
        OrgId = previous.OrgId,
        ScanId = scanId,
        FindingId = previous.FindingId,
        Status = FindingStatus.Persistent,
        Severity = previous.Severity,
        Title = previous.Title,
        Description = previous.Description,
        Impact = previous.Impact,
        Remediation = previous.Remediation,
        HttpMethod = previous.HttpMethod,
        Evidence = previous.Evidence,
        Source = previous.Source,
        AddedByExpertId = previous.AddedByExpertId,
        DetectedAt = previous.DetectedAt,
        // an expert's verdict is about the vulnerability, not about one scan
        ValidationStatus = previous.ValidationStatus,
        ValidationNote = previous.ValidationNote,
        ValidatedBy = previous.ValidatedBy,
        ValidatedAt = previous.ValidatedAt,
        NotRetested = true
    };

    public void SetStatus(FindingStatus status) => Status = status;

    public void Validate(ValidationStatus decision, string? note, Guid expertId, DateTimeOffset now)
    {
        if (decision == ValidationStatus.Pending)
        {
            throw new DomainRuleException("validation_decision_required", "Choose confirmed or false_positive.");
        }
        if (!IsPresent)
        {
            throw new DomainRuleException("validation_fixed_finding", "A fixed finding has nothing to validate.");
        }

        ValidationStatus = decision;
        ValidationNote = Clip(note, Finding.FalsePositiveReasonMaxLength);
        ValidatedBy = expertId;
        ValidatedAt = now;
    }

    /// <summary>
    /// An expert checked by hand and it is gone. The row becomes the Fixed row of its scan, so the next scan
    /// has nothing to carry forward, and finding it again is a regression.
    /// </summary>
    public void MarkFixed(string note, Guid expertId, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(note);
        if (!IsPresent)
        {
            throw new DomainRuleException("finding_already_fixed", "This finding is already fixed.");
        }

        Status = FindingStatus.Fixed;
        NotRetested = false;
        ValidationNote = Clip(note, Finding.FalsePositiveReasonMaxLength);
        ValidatedBy = expertId;
        ValidatedAt = now;
    }

    private static string? Clip(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }
        var trimmed = value.Trim();
        return trimmed.Length > max ? trimmed[..max] : trimmed;
    }
}
