using System.ComponentModel.DataAnnotations;
using Penloop.Domain.Enums;

namespace Penloop.Api.Features.Websites;

public sealed record AddWebsiteRequest(
    [Required, StringLength(150)] string Name,
    [Required, StringLength(300)] string Domain);

/// <param name="IncludedPaths">"https://app.acme.com/*" or "/shop/*". "*" is allowed at the end only.</param>
/// <param name="ExcludedPaths">Never requested, even when an included path covers them.</param>
/// <param name="Authorize">The signature: true lets PenLoop test this scope until the date. False saves the scope and stops testing.</param>
public sealed record SaveScopeRequest(
    [Required, MinLength(1, ErrorMessage = "Add at least one path to test."), MaxLength(50)] IReadOnlyList<string> IncludedPaths,
    [MaxLength(50)] IReadOnlyList<string>? ExcludedPaths,
    TestLevel TestLevel,
    DateTimeOffset AuthorizationExpiresAt,
    bool Authorize);

public sealed record SeverityCounts(int Critical, int High, int Medium, int Low)
{
    public static SeverityCounts From(IReadOnlyDictionary<Severity, int> counts) => new(
        counts.GetValueOrDefault(Severity.Critical), counts.GetValueOrDefault(Severity.High),
        counts.GetValueOrDefault(Severity.Medium), counts.GetValueOrDefault(Severity.Low));
}

public sealed record LastScanResponse(Guid Id, int CycleNumber, ScanStatus Status, DateTime CreatedAt, DateTime? CompletedAt);

/// <param name="OpenFindings">From the last completed scan. Null when no scan has finished yet.</param>
public sealed record WebsiteSummary(
    Guid Id, string Name, string Domain, VerificationStatus VerificationStatus, ScanCadence ScanCadence, DateTime? NextScanAt,
    LastScanResponse? LastScan, SeverityCounts? OpenFindings);

public sealed record DnsRecordResponse(string Type, string Host, string Value);

public sealed record ScopeResponse(
    IReadOnlyList<string> IncludedPaths, IReadOnlyList<string> ExcludedPaths, TestLevel TestLevel,
    DateTime AuthorizationExpiresAt, bool IsAuthorized, DateTime UpdatedAt);

public sealed record WebsiteDetails(
    Guid Id, string Name, string Domain, VerificationStatus VerificationStatus, DateTime? VerifiedAt, DateTime CreatedAt,
    DnsRecordResponse DnsRecord, ScopeResponse? Scope, bool CanStartScan, ScanCadence ScanCadence, DateTime? NextScanAt,
    LastScanResponse? LastScan, SeverityCounts? OpenFindings);
