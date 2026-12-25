using System.Security.Cryptography;
using DnC.Application.Common;
using DnC.Application.Domains;
using DnC.Application.Projects;
using DnC.Domain.Authorizations;
using DnC.Domain.Projects;
using DnC.Infrastructure.Audit;
using DnC.Infrastructure.Persistence;
using DnC.Infrastructure.Projects;
using DnC.Infrastructure.Scans;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace DnC.Infrastructure.Domains;

/// <summary>
/// Proving the client controls the domain: we give them a random token, they publish it in a TXT
/// record, we look it up. Nothing can be scanned before this succeeds.
/// </summary>
public sealed class DomainVerificationService(
    AppDbContext db,
    IDnsTxtLookup dns,
    AuditTrail audit,
    ScanCanceller scans,
    IOptions<DomainVerificationOptions> options,
    TimeProvider clock,
    ILogger<DomainVerificationService> logger) : IDomainVerificationService
{
    private readonly DomainVerificationOptions _options = options.Value;

    public async Task<Result<DomainVerificationInstructions>> GetInstructionsAsync(Guid projectId, CancellationToken ct)
    {
        var domain = await db.Domains.AsNoTracking().FirstOrDefaultAsync(d => d.ProjectId == projectId, ct);
        return domain is null ? Error.NotFound("Project") : Instructions(domain);
    }

    public async Task<Result<DomainVerificationInstructions>> IssueTokenAsync(Guid projectId, CancellationToken ct)
    {
        var domain = await db.Domains.FirstOrDefaultAsync(d => d.ProjectId == projectId, ct);
        if (domain is null)
        {
            return Error.NotFound("Project");
        }
        if (domain.IsVerified)
        {
            return Error.Conflict("domain_already_verified", "The domain is already verified.");
        }

        // 24 random bytes: unguessable, so only someone who can read our answer can publish it
        domain.IssueToken(Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(24)), clock.GetUtcNow());
        audit.Add("domain.token_issued", "domain", domain.Id, domain.OrgId, new { domain.Hostname });
        await db.SaveChangesAsync(ct);

        return Instructions(domain);
    }

    public async Task<Result<DomainCheckResponse>> CheckAsync(Guid projectId, CancellationToken ct)
    {
        var domain = await db.Domains.FirstOrDefaultAsync(d => d.ProjectId == projectId, ct);
        if (domain is null)
        {
            return Error.NotFound("Project");
        }
        if (domain.IsVerified)
        {
            return Response(domain, DomainCheckOutcome.Verified);
        }

        var checkedHostname = domain.Hostname;
        var checkedToken = domain.VerificationToken;
        var outcome = await LookUpAsync(domain, ct);

        // The lookup can take seconds. If the domain was changed or got a new token meanwhile,
        // the answer is about something that is no longer there.
        var current = await db.Domains.AsNoTracking()
            .Where(d => d.Id == domain.Id)
            .Select(d => new { d.Hostname, d.VerificationToken })
            .FirstOrDefaultAsync(ct);
        if (current is null || current.Hostname != checkedHostname || current.VerificationToken != checkedToken)
        {
            return ChangedDuringCheck();
        }

        domain.RecordCheck(outcome, clock.GetUtcNow());
        // every attempt is recorded, successful or not (spec, Phase 3)
        audit.Add("domain.check", "domain", domain.Id, domain.OrgId, new { domain.Hostname, outcome = outcome.ToString() });
        if (outcome == DomainCheckOutcome.Verified)
        {
            var project = await db.Projects.FirstAsync(p => p.Id == projectId, ct);
            project.Touch(clock.GetUtcNow());
        }

        try
        {
            // RowVersion: a change that lands between the re-read above and this save also fails the check
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ChangedDuringCheck();
        }

        return Response(domain, outcome);
    }

    public Task<Result<ProjectDetails>> ChangeDomainAsync(Guid projectId, ChangeDomainRequest request, CancellationToken ct) =>
        scans.RunWithRetryAsync(() => ChangeDomainOnceAsync(projectId, request, ct), ct);

    private async Task<Result<ProjectDetails>> ChangeDomainOnceAsync(Guid projectId, ChangeDomainRequest request, CancellationToken ct)
    {
        Hostname.TryNormalize(request.Domain, out var hostname);

        var domain = await db.Domains.FirstOrDefaultAsync(d => d.ProjectId == projectId, ct);
        if (domain is null)
        {
            return Error.NotFound("Project");
        }
        if (domain.Hostname == hostname)
        {
            return Error.Conflict("domain_unchanged", "That is already the project's domain.");
        }
        if (await db.Domains.AnyAsync(d => d.Hostname == hostname && d.Id != domain.Id, ct))
        {
            return Error.Conflict("domain_already_added", $"{hostname} is already a project in your organization.");
        }

        var now = clock.GetUtcNow();
        var previous = domain.Hostname;
        domain.ChangeHostname(hostname);

        // The permission was for the old site. It stops counting in the same transaction,
        // and a scan still running against the old site is told to stop.
        var active = await db.ScanAuthorizations.Where(a => a.ProjectId == projectId && a.RevokedAt == null).ToListAsync(ct);
        foreach (var authorization in active)
        {
            authorization.Revoke(AuthorizationRevokeReason.DomainChanged, now);
            audit.Add("authorization.revoked", "authorization", authorization.Id, authorization.OrgId, new { reason = "domain_changed" });
        }
        await scans.CancelActiveForProjectAsync(projectId, "The project's domain changed.", ct);

        var project = await db.Projects.FirstAsync(p => p.Id == projectId, ct);
        project.Touch(now);
        audit.Add("domain.changed", "domain", domain.Id, domain.OrgId, new { from = previous, to = hostname });

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsDuplicateKey())
        {
            return Error.Conflict("domain_already_added", $"{hostname} is already a project in your organization.");
        }

        return (await ProjectReadModel.LoadAsync(db, projectId, now, ct))!;
    }

    private static Error ChangedDuringCheck() =>
        Error.Conflict("domain_changed_during_check", "The domain or its token changed while we were checking. Check again.");

    private async Task<DomainCheckOutcome> LookUpAsync(ProjectDomain domain, CancellationToken ct)
    {
        if (domain.VerificationToken is null)
        {
            return DomainCheckOutcome.NoTokenIssued;
        }

        try
        {
            var records = await dns.GetTxtRecordsAsync(RecordName(domain), ct);
            if (records.Count == 0)
            {
                return DomainCheckOutcome.RecordNotFound;
            }

            var expected = RecordValue(domain);
            return records.Any(r => string.Equals(r.Trim(), expected, StringComparison.Ordinal))
                ? DomainCheckOutcome.Verified
                : DomainCheckOutcome.WrongValue;
        }
        catch (DnsLookupException ex)
        {
            logger.LogWarning(ex, "TXT lookup failed for {Hostname}", domain.Hostname);
            return DomainCheckOutcome.LookupFailed;
        }
    }

    private DomainCheckResponse Response(ProjectDomain domain, DomainCheckOutcome outcome) => new(
        outcome == DomainCheckOutcome.Verified,
        outcome,
        outcome switch
        {
            DomainCheckOutcome.Verified => "The domain is verified.",
            DomainCheckOutcome.NoTokenIssued => "Generate the TXT record first.",
            DomainCheckOutcome.RecordNotFound =>
                $"No TXT record found at {RecordName(domain)}. If you just added it, DNS may need a few minutes to update.",
            DomainCheckOutcome.WrongValue =>
                $"A TXT record exists at {RecordName(domain)} but its value doesn't match. Copy the value again.",
            _ => "We couldn't reach DNS for this domain. Try again in a minute."
        },
        new DomainInfo(domain.Hostname, domain.Status, domain.VerifiedAt, domain.LastCheckedAt, domain.LastCheckOutcome));

    private DomainVerificationInstructions Instructions(ProjectDomain domain) => new(
        domain.Hostname,
        domain.Status,
        "TXT",
        RecordName(domain),
        domain.VerificationToken is null ? null : RecordValue(domain),
        domain.TokenIssuedAt,
        domain.VerifiedAt);

    private string RecordName(ProjectDomain domain) => $"{_options.RecordLabel}.{domain.Hostname}";

    private string RecordValue(ProjectDomain domain) => $"{_options.ValuePrefix}={domain.VerificationToken}";
}
