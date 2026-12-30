using Microsoft.EntityFrameworkCore;
using Penloop.Api.Common;
using Penloop.Api.Features.Scans;
using Penloop.Domain.Entities;
using Penloop.Domain.Enums;
using Penloop.Domain.Rules;
using Penloop.Infrastructure.Persistence;
using Penloop.Infrastructure.Services;

namespace Penloop.Api.Features.Findings;

public sealed class FindingsService(PenloopDbContext db, ScanQueue queue, CurrentUser user)
{
    private IQueryable<Finding> Mine => db.Findings.Where(f => f.Website!.OrganizationId == user.OrganizationId);

    private IQueryable<SecurityScan> MyScans => db.SecurityScans.Where(s => s.Website!.OrganizationId == user.OrganizationId);

    public async Task<IReadOnlyList<FindingSummary>> ListAsync(
        Guid scanId, Severity? severity, FindingLifecycleState? state, CancellationToken ct)
    {
        if (!await MyScans.AnyAsync(s => s.Id == scanId, ct))
        {
            throw ApiException.NotFound("The scan");
        }

        var findings = await Mine.AsNoTracking()
            .Where(f => f.ScanId == scanId
                && (severity == null || f.Severity == severity)
                && (state == null || f.LifecycleState == state))
            .OrderBy(f => f.Severity).ThenBy(f => f.Title) // the ENUM order in MySQL: critical first
            .ToListAsync(ct);
        return findings.Select(ToSummary).ToList();
    }

    public async Task<FindingDetails> GetAsync(Guid id, CancellationToken ct)
    {
        var finding = await Mine.AsNoTracking().Include(f => f.Scan).Include(f => f.Website).FirstOrDefaultAsync(f => f.Id == id, ct)
            ?? throw ApiException.NotFound("The finding");

        var history = await db.Findings
            .Where(f => f.WebsiteId == finding.WebsiteId && f.Title == finding.Title && f.AffectedAsset == finding.AffectedAsset)
            .OrderByDescending(f => f.Scan!.CycleNumber)
            .Select(f => new FindingHistoryItem(f.ScanId, f.Scan!.CycleNumber, f.LifecycleState, f.Scan.CompletedAt))
            .ToListAsync(ct);

        return new FindingDetails(
            finding.Id, finding.WebsiteId, finding.Website!.Domain, finding.ScanId, finding.Scan!.CycleNumber, finding.Title, finding.Severity,
            finding.LifecycleState, finding.AffectedAsset, finding.EvidencePayload, finding.ImpactSummary, finding.SuggestedFix,
            finding.RetestRequested, finding.FirstSeenCycle, finding.CreatedAt, history);
    }

    /// <summary>Starts a new cycle. It looks at the page of this finding again, and says "verified clean" or "still open".</summary>
    public async Task<RetestResponse> RetestAsync(Guid id, CancellationToken ct)
    {
        var finding = await Mine.Include(f => f.Website!.Scope).Include(f => f.Website!.Organization).FirstOrDefaultAsync(f => f.Id == id, ct)
            ?? throw ApiException.NotFound("The finding");
        if (!finding.IsOpen)
        {
            throw ApiException.Conflict("This finding is already verified clean.");
        }

        var plan = PlanCatalog.Get(finding.Website!.Organization!.PlanTier);
        if (plan.RetestsPerCycle is { } limit && await db.Findings.CountAsync(f => f.ScanId == finding.ScanId && f.RetestRequested, ct) >= limit)
        {
            throw ApiException.Forbidden($"The {plan.Name} plan includes {limit} re-test per cycle.");
        }

        finding.RetestRequested = true; // saved together with the scan
        var scan = ScansService.Require(await queue.AddAsync(finding.Website, ScanCadence.OneTime, ct));
        return new RetestResponse(finding.Id, scan.Id, scan.CycleNumber);
    }

    /// <param name="with">The older scan to compare with. Without it, the completed scan just before this one.</param>
    public async Task<CompareResponse> CompareAsync(Guid scanId, Guid? with, CancellationToken ct)
    {
        var current = await MyScans.AsNoTracking().Include(s => s.Findings).FirstOrDefaultAsync(s => s.Id == scanId, ct)
            ?? throw ApiException.NotFound("The scan");
        if (current.Status != ScanStatus.Completed)
        {
            throw ApiException.Conflict("The scan is not completed yet.");
        }

        var older = MyScans.AsNoTracking().Include(s => s.Findings)
            .Where(s => s.WebsiteId == current.WebsiteId && s.Status == ScanStatus.Completed && s.CycleNumber < current.CycleNumber);
        var baseline = with is null
            ? await older.OrderByDescending(s => s.CycleNumber).FirstOrDefaultAsync(ct)
            : await older.FirstOrDefaultAsync(s => s.Id == with, ct) ?? throw ApiException.NotFound("An older completed scan of this website with this id");

        var before = Open(baseline);
        var now = Open(current);
        var added = now.Where(f => !before.ContainsKey(f.Key)).Select(f => f.Value).ToList();
        var baselineCycle = baseline?.CycleNumber ?? 0;

        return new CompareResponse(
            baseline is null ? null : ToCycle(baseline, before.Count),
            ToCycle(current, now.Count),
            Sorted(added.Where(f => f.FirstSeenCycle <= baselineCycle)), // seen before, clean in the baseline, and here again
            Sorted(added.Where(f => f.FirstSeenCycle > baselineCycle)),
            Sorted(now.Where(f => before.ContainsKey(f.Key)).Select(f => f.Value)),
            Sorted(before.Where(f => !now.ContainsKey(f.Key)).Select(f => f.Value)));
    }

    private static Dictionary<(string, string), Finding> Open(SecurityScan? scan) =>
        scan?.Findings.Where(f => f.IsOpen).ToDictionary(f => f.Key) ?? [];

    private static CompareCycle ToCycle(SecurityScan scan, int open) => new(scan.Id, scan.CycleNumber, scan.CompletedAt, open);

    private static List<FindingSummary> Sorted(IEnumerable<Finding> findings) =>
        findings.OrderBy(f => f.Severity).ThenBy(f => f.Title).Select(ToSummary).ToList();

    private static FindingSummary ToSummary(Finding f) =>
        new(f.Id, f.Title, f.Severity, f.LifecycleState, f.AffectedAsset, f.ImpactSummary, f.FirstSeenCycle, f.RetestRequested);
}
