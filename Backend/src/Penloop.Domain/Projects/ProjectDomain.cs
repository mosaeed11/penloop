using Penloop.Domain.Common;

namespace Penloop.Domain.Projects;

public enum DomainStatus
{
    Unverified,
    Verified
}

/// <summary>Why the last "check now" did not verify the domain. Shown to the client as is.</summary>
public enum DomainCheckOutcome
{
    Verified,
    NoTokenIssued,
    RecordNotFound,
    WrongValue,
    LookupFailed
}

/// <summary>
/// The domain of a project and proof that the client controls it: a TXT record with a token we gave them.
/// One per project. Table: domains.
/// </summary>
public class ProjectDomain : IOrgOwned
{
    private ProjectDomain() { }

    public Guid Id { get; private set; }
    public Guid OrgId { get; private set; }
    public Guid ProjectId { get; private set; }
    public string Hostname { get; private set; } = null!;
    public DomainStatus Status { get; private set; }
    public string? VerificationToken { get; private set; }
    public DateTimeOffset? TokenIssuedAt { get; private set; }
    public DateTimeOffset? VerifiedAt { get; private set; }
    public DateTimeOffset? LastCheckedAt { get; private set; }
    public DomainCheckOutcome? LastCheckOutcome { get; private set; }

    public bool IsVerified => Status == DomainStatus.Verified;

    public static ProjectDomain Create(Guid orgId, Guid projectId, string hostname) => new()
    {
        Id = Guid.CreateVersion7(),
        OrgId = orgId,
        ProjectId = projectId,
        Hostname = hostname,
        Status = DomainStatus.Unverified
    };

    /// <summary>Gives the client a token to publish. A new call replaces the old token.</summary>
    public void IssueToken(string token, DateTimeOffset now)
    {
        if (IsVerified)
        {
            throw new DomainRuleException("domain_already_verified", "The domain is already verified.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        VerificationToken = token;
        TokenIssuedAt = now;
    }

    public void RecordCheck(DomainCheckOutcome outcome, DateTimeOffset now)
    {
        LastCheckedAt = now;
        LastCheckOutcome = outcome;

        if (outcome == DomainCheckOutcome.Verified)
        {
            if (VerificationToken is null)
            {
                throw new DomainRuleException("domain_no_token", "A token has to be issued before the domain can be verified.");
            }
            Status = DomainStatus.Verified;
            VerifiedAt = now;
        }
    }

    /// <summary>
    /// A new hostname is a different site: proof of the old one means nothing for it,
    /// so the domain goes back to unverified and needs a fresh token.
    /// </summary>
    public void ChangeHostname(string hostname)
    {
        Hostname = hostname;
        Status = DomainStatus.Unverified;
        VerificationToken = null;
        TokenIssuedAt = null;
        VerifiedAt = null;
        LastCheckedAt = null;
        LastCheckOutcome = null;
    }
}
