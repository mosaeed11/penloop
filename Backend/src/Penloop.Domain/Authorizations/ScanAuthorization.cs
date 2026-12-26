using Penloop.Domain.Common;
using Penloop.Domain.Projects;

namespace Penloop.Domain.Authorizations;

public enum TestProfile
{
    Basic,
    Advanced
}

public enum AuthorizationRevokeReason
{
    ReplacedByNewAuthorization,
    DomainChanged,
    RevokedByClient
}

/// <summary>
/// The client's signed permission to test their site: what is in scope, the rules of engagement,
/// and until when. Kept forever as legal evidence; it is revoked, never edited or deleted.
/// Changing the scope means signing a new authorization, which revokes the old one.
/// </summary>
public class ScanAuthorization : IOrgOwned
{
    public const int RulesMaxLength = 4000;

    private ScanAuthorization() { }

    public Guid Id { get; private set; }
    public Guid OrgId { get; private set; }
    public Guid ProjectId { get; private set; }

    /// <summary>The verified domain at the moment of signing.</summary>
    public string Hostname { get; private set; } = null!;

    public List<string> InScope { get; private set; } = [];
    public List<string> OutOfScope { get; private set; } = [];
    public TestProfile Profile { get; private set; }
    public string RulesOfEngagement { get; private set; } = null!;

    /// <summary>The terms version the signer accepted.</summary>
    public string PolicyVersion { get; private set; } = null!;

    public Guid AcceptedBy { get; private set; }
    public DateTimeOffset AcceptedAt { get; private set; }
    public string? AcceptedFromIp { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }
    public AuthorizationRevokeReason? RevokedReason { get; private set; }

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && ExpiresAt > now;

    public static ScanAuthorization Sign(
        ProjectDomain domain,
        IReadOnlyCollection<string> inScope,
        IReadOnlyCollection<string> outOfScope,
        TestProfile profile,
        string rulesOfEngagement,
        string policyVersion,
        Guid acceptedBy,
        string? acceptedFromIp,
        DateTimeOffset expiresAt,
        DateTimeOffset now)
    {
        if (!domain.IsVerified)
        {
            throw new DomainRuleException("domain_not_verified", "Verify the domain before signing an authorization.");
        }
        if (expiresAt <= now)
        {
            throw new DomainRuleException("authorization_expiry_in_past", "The expiry date must be in the future.");
        }
        if (inScope.Count == 0)
        {
            throw new DomainRuleException("authorization_empty_scope", "At least one asset must be in scope.");
        }
        ArgumentException.ThrowIfNullOrWhiteSpace(rulesOfEngagement);
        ArgumentException.ThrowIfNullOrWhiteSpace(policyVersion);

        return new ScanAuthorization
        {
            Id = Guid.CreateVersion7(),
            OrgId = domain.OrgId,
            ProjectId = domain.ProjectId,
            Hostname = domain.Hostname,
            InScope = [.. inScope.Distinct()],
            OutOfScope = [.. outOfScope.Distinct()],
            Profile = profile,
            RulesOfEngagement = rulesOfEngagement.Trim(),
            PolicyVersion = policyVersion,
            AcceptedBy = acceptedBy,
            AcceptedAt = now,
            AcceptedFromIp = acceptedFromIp,
            ExpiresAt = expiresAt
        };
    }

    public bool Covers(string host) => ScopeRules.IsAllowed(host, InScope, OutOfScope);

    public void Revoke(AuthorizationRevokeReason reason, DateTimeOffset now)
    {
        if (RevokedAt is not null)
        {
            return;
        }
        RevokedAt = now;
        RevokedReason = reason;
    }
}
