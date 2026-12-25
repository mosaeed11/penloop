using DnC.Application.Common;
using DnC.Application.Projects;
using DnC.Domain.Authorizations;
using DnC.Domain.Projects;
using FluentValidation;

namespace DnC.Application.Domains;

/// <summary>What the client must add to their DNS: a TXT record named RecordName with RecordValue.</summary>
public sealed record DomainVerificationInstructions(
    string Hostname,
    DomainStatus Status,
    string RecordType,
    string RecordName,
    string? RecordValue,
    DateTimeOffset? TokenIssuedAt,
    DateTimeOffset? VerifiedAt);

public sealed record DomainCheckResponse(bool Verified, DomainCheckOutcome Outcome, string Message, DomainInfo Domain);

public sealed record ChangeDomainRequest(string Domain);

/// <summary>
/// Signing the authorization. Accept must be true: the client explicitly agrees, and that moment
/// (user, time, IP, terms version) is stored as legal evidence.
/// </summary>
public sealed record SignAuthorizationRequest(
    IReadOnlyList<string> InScope,
    IReadOnlyList<string>? OutOfScope,
    TestProfile Profile,
    string RulesOfEngagement,
    DateTimeOffset ExpiresAt,
    string PolicyVersion,
    bool Accept);

public sealed record AuthorizationResponse(
    Guid Id,
    Guid ProjectId,
    string Hostname,
    IReadOnlyList<string> InScope,
    IReadOnlyList<string> OutOfScope,
    TestProfile Profile,
    string RulesOfEngagement,
    string PolicyVersion,
    Guid AcceptedBy,
    DateTimeOffset AcceptedAt,
    DateTimeOffset ExpiresAt,
    bool IsActive,
    DateTimeOffset? RevokedAt,
    AuthorizationRevokeReason? RevokedReason);

/// <summary>Looks up TXT records. Behind an interface so tests don't depend on real DNS.</summary>
public interface IDnsTxtLookup
{
    /// <summary>The TXT strings at <paramref name="name"/>; empty when the name has none.</summary>
    /// <exception cref="DnsLookupException">The lookup itself failed (timeout, server error).</exception>
    Task<IReadOnlyList<string>> GetTxtRecordsAsync(string name, CancellationToken ct);
}

public sealed class DnsLookupException(string message, Exception? inner = null) : Exception(message, inner);

public interface IDomainVerificationService
{
    Task<Result<DomainVerificationInstructions>> GetInstructionsAsync(Guid projectId, CancellationToken ct);
    Task<Result<DomainVerificationInstructions>> IssueTokenAsync(Guid projectId, CancellationToken ct);
    Task<Result<DomainCheckResponse>> CheckAsync(Guid projectId, CancellationToken ct);
    Task<Result<ProjectDetails>> ChangeDomainAsync(Guid projectId, ChangeDomainRequest request, CancellationToken ct);
}

public interface IScanAuthorizationService
{
    Task<Result<AuthorizationResponse?>> GetActiveAsync(Guid projectId, CancellationToken ct);
    Task<Result<IReadOnlyList<AuthorizationResponse>>> HistoryAsync(Guid projectId, CancellationToken ct);
    Task<Result<AuthorizationResponse>> SignAsync(Guid projectId, SignAuthorizationRequest request, CancellationToken ct);
    Task<Result> RevokeAsync(Guid projectId, CancellationToken ct);
}

public sealed class ChangeDomainRequestValidator : AbstractValidator<ChangeDomainRequest>
{
    public ChangeDomainRequestValidator() =>
        RuleFor(x => x.Domain).NotEmpty().Must(d => Hostname.TryNormalize(d, out _))
            .WithMessage("Enter a domain such as shop.example.com (no IP addresses).");
}

public sealed class SignAuthorizationRequestValidator : AbstractValidator<SignAuthorizationRequest>
{
    public SignAuthorizationRequestValidator()
    {
        // Must runs even when NotEmpty failed, so it has to cope with null (a missing field is a 400, not a 500)
        RuleFor(x => x.InScope).NotEmpty().Must(l => l is null || l.Count <= ScopeRules.MaxEntries)
            .WithMessage($"At most {ScopeRules.MaxEntries} entries.");
        RuleForEach(x => x.InScope).NotEmpty().MaximumLength(300);
        RuleForEach(x => x.OutOfScope).NotEmpty().MaximumLength(300);
        RuleFor(x => x.OutOfScope).Must(l => l is null || l.Count <= ScopeRules.MaxEntries)
            .WithMessage($"At most {ScopeRules.MaxEntries} entries.");
        RuleFor(x => x.Profile).IsInEnum();
        RuleFor(x => x.RulesOfEngagement).NotEmpty().MaximumLength(ScanAuthorization.RulesMaxLength);
        RuleFor(x => x.PolicyVersion).NotEmpty().MaximumLength(20);
        RuleFor(x => x.Accept).Equal(true).WithMessage("You have to accept the authorization explicitly.");
    }
}
