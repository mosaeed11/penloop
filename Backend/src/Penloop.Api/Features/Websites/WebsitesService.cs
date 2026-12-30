using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Penloop.Api.Common;
using Penloop.Domain.Entities;
using Penloop.Domain.Enums;
using Penloop.Domain.Rules;
using Penloop.Infrastructure.Persistence;
using Penloop.Infrastructure.Services;

namespace Penloop.Api.Features.Websites;

public sealed class WebsitesService(PenloopDbContext db, DnsVerificationService dns, CurrentUser user, TimeProvider clock)
{
    private static readonly TimeSpan LongestAuthorization = TimeSpan.FromDays(366);

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    private IQueryable<Website> Mine => db.Websites.Where(w => w.OrganizationId == user.OrganizationId);

    public async Task<IReadOnlyList<WebsiteSummary>> ListAsync(CancellationToken ct)
    {
        var websites = await Mine.AsNoTracking().OrderBy(w => w.Name).ToListAsync(ct);
        var results = await LastResultsAsync(websites.Select(w => w.Id).ToList(), ct);
        return websites.Select(w =>
        {
            var (last, open) = results.GetValueOrDefault(w.Id);
            return new WebsiteSummary(w.Id, w.Name, w.Domain, w.VerificationStatus, w.ScanCadence, w.NextScanAt, last, open);
        }).ToList();
    }

    public async Task<WebsiteDetails> GetAsync(Guid id, CancellationToken ct)
    {
        var website = await FindAsync(id, ct);
        var (last, open) = (await LastResultsAsync([id], ct)).GetValueOrDefault(id);
        var scope = website.Scope is { } s
            ? new ScopeResponse(s.Included, s.Excluded, s.TestLevel, s.AuthorizationExpiresAt, s.IsAuthorized, s.UpdatedAt)
            : null;
        return new WebsiteDetails(
            website.Id, website.Name, website.Domain, website.VerificationStatus, website.VerifiedAt, website.CreatedAt,
            new DnsRecordResponse("TXT", DnsVerificationService.RecordHost(website.Domain), website.DnsTxtToken),
            scope, website.CanBeTested(Now), website.ScanCadence, website.NextScanAt, last, open);
    }

    public async Task<WebsiteDetails> AddAsync(AddWebsiteRequest request, CancellationToken ct)
    {
        if (!Hostname.TryNormalize(request.Domain, out var domain))
        {
            throw ApiException.BadRequest("Enter a domain like app.example.com.");
        }

        var website = new Website
        {
            OrganizationId = user.OrganizationId,
            Name = request.Name.Trim(),
            Domain = domain,
            DnsTxtToken = $"penloop-verify-{Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant()}",
            CreatedAt = Now
        };

        // The lock on the organization row makes two requests at the same moment count one after the other.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var organization = await db.Organizations
            .FromSql($"SELECT * FROM organizations WHERE id = {user.OrganizationId} FOR UPDATE").AsNoTracking().SingleAsync(ct);
        var plan = PlanCatalog.Get(organization.PlanTier);
        if (plan.MaxWebsites is { } limit && await Mine.CountAsync(ct) >= limit)
        {
            throw ApiException.Forbidden($"The {plan.Name} plan includes {limit} website{(limit == 1 ? "" : "s")}. Upgrade to add more.");
        }

        db.Websites.Add(website);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsDuplicate())
        {
            throw ApiException.Conflict("This domain is already in your list.");
        }
        await transaction.CommitAsync(ct);
        return await GetAsync(website.Id, ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var website = await FindAsync(id, ct);
        if (await db.SecurityScans.AnyAsync(s => s.WebsiteId == id && (s.Status == ScanStatus.Queued || s.Status == ScanStatus.Running), ct))
        {
            throw ApiException.Conflict("Cancel the running scan first.");
        }
        // scans, findings and reviews go with it (ON DELETE CASCADE)
        await db.Websites.Where(w => w.Id == website.Id).ExecuteDeleteAsync(ct);
    }

    public async Task<(WebsiteDetails Website, string Message)> VerifyDnsAsync(Guid id, CancellationToken ct)
    {
        var website = await FindAsync(id, ct);
        var message = "The domain is verified.";

        if (website.VerificationStatus != VerificationStatus.Verified)
        {
            switch (await dns.CheckAsync(website, ct))
            {
                case DnsCheck.Match:
                    website.VerificationStatus = VerificationStatus.Verified;
                    website.VerifiedAt = Now;
                    break;
                case DnsCheck.NoMatch:
                    website.VerificationStatus = VerificationStatus.Failed;
                    message = "The TXT record was not found yet. DNS changes can take a while, try again in a few minutes.";
                    break;
                default:
                    message = "DNS did not answer. Try again in a minute.";
                    break;
            }
            await db.SaveChangesAsync(ct);
        }

        return (await GetAsync(id, ct), message);
    }

    public async Task<WebsiteDetails> SaveScopeAsync(Guid id, SaveScopeRequest request, CancellationToken ct)
    {
        var website = await FindAsync(id, ct);
        var expiresAt = request.AuthorizationExpiresAt.UtcDateTime;

        if (request.Authorize && website.VerificationStatus != VerificationStatus.Verified)
        {
            throw ApiException.Conflict("Verify the domain before you authorize testing.");
        }
        if (expiresAt <= Now || expiresAt > Now + LongestAuthorization)
        {
            throw ApiException.BadRequest("The authorization has to end in the future, within one year.");
        }

        var included = Patterns(request.IncludedPaths, website.Domain);
        var excluded = Patterns(request.ExcludedPaths ?? [], website.Domain);

        var scope = website.Scope;
        if (scope is null)
        {
            scope = new WebsiteScope { WebsiteId = id, IncludedPaths = included };
            db.WebsiteScopes.Add(scope);
        }
        scope.IncludedPaths = included;
        scope.ExcludedPaths = excluded.Length > 0 ? excluded : null;
        scope.TestLevel = request.TestLevel;
        scope.AuthorizationExpiresAt = expiresAt;
        scope.IsAuthorized = request.Authorize;
        scope.UpdatedAt = Now;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsDuplicate())
        {
            throw ApiException.Conflict("The scope was saved by someone else a moment ago. Reload and try again.");
        }

        // A scan that started with the old scope must not go on with it.
        await db.SecurityScans
            .Where(s => s.WebsiteId == id && (s.Status == ScanStatus.Queued || s.Status == ScanStatus.Running))
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Status, ScanStatus.Cancelled)
                .SetProperty(x => x.FailureReason, "The scope was changed.")
                .SetProperty(x => x.CompletedAt, Now), ct);
        await transaction.CommitAsync(ct);

        return await GetAsync(id, ct);
    }

    private async Task<Website> FindAsync(Guid id, CancellationToken ct) =>
        await Mine.Include(w => w.Scope).FirstOrDefaultAsync(w => w.Id == id, ct) ?? throw ApiException.NotFound("The website");

    private static string Patterns(IEnumerable<string> lines, string domain) => string.Join('\n', lines
        .Select(line => ScopePattern.TryParse(line, domain, out var pattern)
            ? pattern.ToString()
            : throw ApiException.BadRequest($"\"{line}\" is not a valid path. Use https://{domain}/path/* or /path/*, inside {domain}."))
        .Distinct());

    private async Task<Dictionary<Guid, (LastScanResponse Last, SeverityCounts? Open)>> LastResultsAsync(List<Guid> websiteIds, CancellationToken ct)
    {
        var scans = await db.SecurityScans
            .Where(s => websiteIds.Contains(s.WebsiteId)
                && (s.CycleNumber == db.SecurityScans.Where(x => x.WebsiteId == s.WebsiteId).Max(x => x.CycleNumber)
                    || s.CycleNumber == db.SecurityScans.Where(x => x.WebsiteId == s.WebsiteId && x.Status == ScanStatus.Completed).Max(x => (int?)x.CycleNumber)))
            .Select(s => new { s.WebsiteId, Scan = new LastScanResponse(s.Id, s.CycleNumber, s.Status, s.CreatedAt, s.CompletedAt) })
            .ToListAsync(ct);

        var completed = scans.Where(s => s.Scan.Status == ScanStatus.Completed).Select(s => s.Scan.Id).ToList();
        var counts = await db.Findings
            .Where(f => completed.Contains(f.ScanId) && f.LifecycleState != FindingLifecycleState.VerifiedClean)
            .GroupBy(f => new { f.ScanId, f.Severity })
            .Select(g => new { g.Key.ScanId, g.Key.Severity, Count = g.Count() })
            .ToListAsync(ct);

        return scans.GroupBy(s => s.WebsiteId).ToDictionary(g => g.Key, g =>
        {
            var last = g.MaxBy(s => s.Scan.CycleNumber)!.Scan;
            var done = g.Where(s => s.Scan.Status == ScanStatus.Completed).MaxBy(s => s.Scan.CycleNumber)?.Scan;
            var open = done is null ? null : SeverityCounts.From(counts.Where(c => c.ScanId == done.Id).ToDictionary(c => c.Severity, c => c.Count));
            return (last, open);
        });
    }
}
