namespace Penloop.Api.Features.Websites;

/// <summary>
/// Names used in the TXT record. They carry the product name, which is still TBD
/// (the spec uses "penloop-verify"), so they come from configuration.
/// </summary>
public sealed class DomainVerificationOptions
{
    public const string Section = "DomainVerification";

    /// <summary>Subdomain that holds the record: _dnc-verify.shop.example.com. Not the root, so it can't clash with SPF.</summary>
    public string RecordLabel { get; set; } = "_dnc-verify";

    /// <summary>Start of the value: dnc-verify=&lt;token&gt;.</summary>
    public string ValuePrefix { get; set; } = "dnc-verify";
}
