namespace Penloop.Domain.Findings;

/// <summary>What proves a finding. Stored as JSON, always masked.</summary>
public sealed record Evidence(string? Request, string? Response, string? Payload, string? Notes, IReadOnlyList<string>? ScreenshotUrls)
{
    public const int FieldMaxLength = 20_000;

    /// <summary>Each field is cut to <see cref="FieldMaxLength"/> first and then masked, so masking time is bounded.</summary>
    public Evidence Masked() => new(
        EvidenceMasker.Apply(Request, FieldMaxLength),
        EvidenceMasker.Apply(Response, FieldMaxLength),
        EvidenceMasker.Apply(Payload, FieldMaxLength),
        EvidenceMasker.Apply(Notes, FieldMaxLength),
        ScreenshotUrls?.Take(10).ToList());
}
