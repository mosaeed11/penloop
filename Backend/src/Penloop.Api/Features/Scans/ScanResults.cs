using Microsoft.EntityFrameworkCore;
using Penloop.Domain.Authorizations;
using Penloop.Domain.Findings;
using Penloop.Domain.Scans;
using Penloop.Infrastructure.Persistence;

namespace Penloop.Api.Features.Scans;

/// <summary>
/// Works out how each finding of a finished scan changed since the previous completed scan of
/// the same project, and the counts stored on the scan. The labelling rules themselves are in
/// <see cref="FindingComparison"/> (domain, unit tested); this class only fetches the sets.
/// Runs without a tenant (workers finish scans), so every query ignores the tenant filter
/// and is scoped by project or scan id instead.
/// </summary>
public sealed class ScanResults(AppDbContext db)
{
    /// <summary>
    /// The scan this one is compared with: same project and same domain. After a domain change the project is
    /// a different site, so its first scan is a new baseline and nothing from the old site follows it.
    /// </summary>
    public async Task<Scan?> PreviousCompletedAsync(Scan scan, CancellationToken ct) =>
        await CompletedOnSameDomain(scan)
            .Where(s => scan.FinishedAt == null || s.FinishedAt < scan.FinishedAt)
            .OrderByDescending(s => s.FinishedAt)
            .FirstOrDefaultAsync(ct);

    /// <summary>The domain a scan ran against is the one its authorization was signed for.</summary>
    private IQueryable<Scan> CompletedOnSameDomain(Scan scan) =>
        from s in db.Scans.IgnoreQueryFilters().AsNoTracking()
        join a in db.ScanAuthorizations.IgnoreQueryFilters() on s.AuthorizationId equals a.Id
        where s.ProjectId == scan.ProjectId && s.Status == ScanStatus.Completed && s.Id != scan.Id
              && a.Hostname == db.ScanAuthorizations.IgnoreQueryFilters().Where(x => x.Id == scan.AuthorizationId).Select(x => x.Hostname).First()
        select s;

    /// <summary>Labels the findings, adds the Fixed rows and completes the scan. The caller saves.</summary>
    /// <param name="tested">Fingerprints of the places this scan really tested, as its worker reported them.</param>
    public async Task CompleteAsync(Scan scan, IReadOnlySet<string> tested, DateTimeOffset now, CancellationToken ct)
    {
        var previous = await PreviousCompletedAsync(scan, ct);

        var current = await db.ScanFindings.IgnoreQueryFilters().Where(f => f.ScanId == scan.Id).ToListAsync(ct);
        var currentIds = current.Select(f => f.FindingId).ToList();

        var previousPresent = previous is null
            ? []
            : await db.ScanFindings.IgnoreQueryFilters().AsNoTracking()
                .Where(f => f.ScanId == previous.Id && f.Status != FindingStatus.Fixed)
                .ToListAsync(ct);
        var inPrevious = previousPresent.Select(f => f.FindingId).ToHashSet();

        // Listed in any earlier completed scan of this domain. Fixed rows count: only something
        // that was there can be fixed, and an expert may have closed the one row it ever had.
        var seenBefore = (await (
                from f in db.ScanFindings.IgnoreQueryFilters()
                join s in CompletedOnSameDomain(scan) on f.ScanId equals s.Id
                where currentIds.Contains(f.FindingId)
                select f.FindingId)
            .Distinct()
            .ToListAsync(ct)).ToHashSet();

        foreach (var row in current)
        {
            row.SetStatus(FindingComparison.Classify(inPrevious.Contains(row.FindingId), seenBefore.Contains(row.FindingId)));
        }

        // Gone from this scan is "fixed" only if this scan looked there again.
        var stillThere = currentIds.ToHashSet();
        var missing = previousPresent.Where(p => !stillThere.Contains(p.FindingId)).ToList();
        var retest = await RetestRuleAsync(scan, tested, missing.Select(m => m.FindingId).ToList(), ct);
        var addedRows = missing
            .Select(p => retest(p) ? ScanFinding.FixedIn(scan.Id, p, now) : ScanFinding.CarriedForward(scan.Id, p, now))
            .ToList();
        db.ScanFindings.AddRange(addedRows);

        var falsePositives = await FalsePositiveIdsAsync(currentIds.Concat(addedRows.Select(r => r.FindingId)).ToList(), ct);
        scan.Complete(Count(current.Concat(addedRows), falsePositives), isBaseline: previous is null, now);
    }

    /// <summary>
    /// Did this scan look for the finding again? Only if the worker says it tested that place. The worker is not
    /// taken at its word: the finding must be automated, its test in the scan's methodology version and profile,
    /// and its host inside the scan's signed scope.
    /// </summary>
    private async Task<Func<ScanFinding, bool>> RetestRuleAsync(Scan scan, IReadOnlySet<string> tested, List<Guid> findingIds, CancellationToken ct)
    {
        if (findingIds.Count == 0)
        {
            return _ => true;
        }

        var tests = await db.MethodologyTests.AsNoTracking()
            .Where(t => t.VersionId == scan.MethodologyVersionId)
            .Select(t => new { t.TestId, t.AdvancedOnly })
            .ToDictionaryAsync(t => t.TestId, t => t.AdvancedOnly, StringComparer.OrdinalIgnoreCase, ct);
        var authorization = await db.ScanAuthorizations.IgnoreQueryFilters().AsNoTracking().FirstAsync(a => a.Id == scan.AuthorizationId, ct);
        var findings = await db.Findings.IgnoreQueryFilters().AsNoTracking()
            .Where(f => findingIds.Contains(f.Id))
            .Select(f => new { f.Id, f.TestId, f.Asset, f.Fingerprint })
            .ToDictionaryAsync(f => f.Id, ct);

        return row =>
            row.Source == FindingSource.Automated
            && findings.TryGetValue(row.FindingId, out var f)
            && tested.Contains(f.Fingerprint)
            && tests.TryGetValue(f.TestId, out var advancedOnly)
            && (!advancedOnly || scan.Profile == TestProfile.Advanced)
            && authorization.Covers(f.Asset);
    }

    /// <summary>
    /// A finding's false-positive flag changed: every completed scan that lists it counts differently now,
    /// not only the one it was changed from (the latest scan feeds the dashboard). The caller saves.
    /// </summary>
    public async Task RecountScansWithAsync(Guid findingId, CancellationToken ct)
    {
        var scanIds = await db.ScanFindings.IgnoreQueryFilters().Where(f => f.FindingId == findingId).Select(f => f.ScanId).Distinct().ToListAsync(ct);
        var scans = await db.Scans.IgnoreQueryFilters().Where(s => scanIds.Contains(s.Id) && s.Status == ScanStatus.Completed).ToListAsync(ct);
        foreach (var scan in scans)
        {
            await RecountAsync(scan, ct);
        }
    }

    /// <summary>Counts again after an expert changed findings of a completed scan.</summary>
    public async Task RecountAsync(Scan scan, CancellationToken ct)
    {
        // Saved rows, with any tracked (changed or new, not yet saved) copy taking their place.
        var tracked = db.ScanFindings.Local.Where(f => f.ScanId == scan.Id).ToDictionary(f => f.Id);
        var saved = await db.ScanFindings.IgnoreQueryFilters().AsNoTracking().Where(f => f.ScanId == scan.Id).ToListAsync(ct);
        var all = saved.Where(r => !tracked.ContainsKey(r.Id)).Concat(tracked.Values).ToList();
        var falsePositives = await FalsePositiveIdsAsync(all.Select(r => r.FindingId).ToList(), ct);
        scan.UpdateSummary(Count(all, falsePositives));
    }

    private async Task<HashSet<Guid>> FalsePositiveIdsAsync(List<Guid> findingIds, CancellationToken ct)
    {
        var ids = (await db.Findings.IgnoreQueryFilters()
            .Where(f => findingIds.Contains(f.Id) && f.IsFalsePositive)
            .Select(f => f.Id)
            .ToListAsync(ct)).ToHashSet();

        // a change made in this unit of work and not saved yet wins over the database
        foreach (var finding in db.Findings.Local.Where(f => findingIds.Contains(f.Id)))
        {
            if (finding.IsFalsePositive) ids.Add(finding.Id); else ids.Remove(finding.Id);
        }
        return ids;
    }

    /// <summary>Severity counts leave out fixed rows and anything marked or validated as a false positive.</summary>
    internal static ScanSummary Count(IEnumerable<ScanFinding> rows, ISet<Guid> falsePositiveFindingIds)
    {
        var list = rows.ToList();
        var open = list.Where(r => r.IsPresent
                                   && r.ValidationStatus != ValidationStatus.FalsePositive
                                   && !falsePositiveFindingIds.Contains(r.FindingId)).ToList();
        return new ScanSummary(
            open.Count(r => r.Severity == Severity.Critical),
            open.Count(r => r.Severity == Severity.High),
            open.Count(r => r.Severity == Severity.Medium),
            open.Count(r => r.Severity == Severity.Low),
            open.Count(r => r.Severity == Severity.Info),
            list.Count(r => r.Status == FindingStatus.New),
            list.Count(r => r.Status == FindingStatus.Fixed),
            list.Count(r => r.Status == FindingStatus.Regression));
    }
}
