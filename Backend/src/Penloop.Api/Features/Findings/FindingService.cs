using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Penloop.Api.Features.Scans;
using Penloop.Domain.Findings;
using Penloop.Domain.Scans;
using Penloop.Infrastructure.Audit;
using Penloop.Infrastructure.Common;
using Penloop.Infrastructure.Persistence;

namespace Penloop.Api.Features.Findings;

/// <summary>
/// Findings as the client sees them. The id in the URL is the scan finding (a finding as one scan
/// saw it); the false-positive flag belongs to the finding itself, so it carries over to later scans.
/// </summary>
public sealed class FindingService(
    AppDbContext db,
    TenantContext tenant,
    ScanResults results,
    AuditTrail audit,
    TimeProvider clock) : IFindingService
{
    // member-init (not a constructor), so EF can translate r.Seen.X and r.Finding.X into SQL
    private sealed class Row
    {
        public ScanFinding Seen { get; init; } = null!;
        public Finding Finding { get; init; } = null!;
    }

    public async Task<Result<PagedResult<FindingListItem>>> ListForScanAsync(Guid scanId, FindingQuery query, CancellationToken ct)
    {
        if (!await db.Scans.AnyAsync(s => s.Id == scanId, ct))
        {
            return Error.NotFound("Scan");
        }
        if (!TryParseAll<Severity>(query.Severity, out var severities))
        {
            return Error.Validation("severity", "Use info, low, medium, high or critical.");
        }
        if (!TryParseAll<FindingStatus>(query.Status, out var statuses))
        {
            return Error.Validation("status", "Use new, persistent, regression, reopened or fixed.");
        }

        var rows = Rows().Where(r => r.Seen.ScanId == scanId);
        if (severities.Count > 0)
        {
            rows = rows.Where(r => severities.Contains(r.Seen.Severity));
        }
        if (statuses.Count > 0)
        {
            rows = rows.Where(r => r.Seen.Status != null && statuses.Contains(r.Seen.Status.Value));
        }
        if (!string.IsNullOrWhiteSpace(query.Endpoint))
        {
            var term = query.Endpoint.Trim().ToLowerInvariant();
            rows = rows.Where(r => r.Finding.Endpoint.Contains(term));
        }
        if (query.IncludeFalsePositives != true)
        {
            rows = rows.Where(r => !r.Finding.IsFalsePositive);
        }

        return await rows
            .OrderByDescending(SeverityRank)
            .ThenBy(r => r.Seen.Title)
            .ThenBy(r => r.Seen.Id) // ties would otherwise move between pages
            .Select(ToListItem)
            .ToPagedAsync(new PageQuery(query.Page, query.PageSize), ct);
    }

    public async Task<Result<FindingDetails>> GetAsync(Guid scanFindingId, CancellationToken ct)
    {
        var row = await Rows().FirstOrDefaultAsync(r => r.Seen.Id == scanFindingId, ct);
        if (row is null)
        {
            return Error.NotFound("Finding");
        }

        var scan = await db.Scans.AsNoTracking().FirstAsync(s => s.Id == row.Seen.ScanId, ct);
        var owasp = await db.MethodologyTests.AsNoTracking()
            .Where(t => t.VersionId == scan.MethodologyVersionId && t.TestId == row.Finding.TestId)
            .Select(t => t.OwaspMapping)
            .FirstOrDefaultAsync(ct);
        return ToDetails(row, owasp);
    }

    public async Task<Result<FindingDetails>> UpdateAsync(Guid scanFindingId, UpdateFindingRequest request, CancellationToken ct)
    {
        var seen = await db.ScanFindings.AsNoTracking().FirstOrDefaultAsync(f => f.Id == scanFindingId, ct);
        if (seen is null)
        {
            return Error.NotFound("Finding");
        }

        var finding = await db.Findings.FirstAsync(f => f.Id == seen.FindingId, ct);
        var now = clock.GetUtcNow();
        if (request.IsFalsePositive)
        {
            finding.MarkFalsePositive(request.Reason!, tenant.RequiredUserId, now);
            audit.Add("finding.false_positive_marked", "finding", finding.Id, finding.OrgId, new { scanFindingId, reason = finding.FalsePositiveReason });
        }
        else if (finding.ClearFalsePositive())
        {
            audit.Add("finding.false_positive_cleared", "finding", finding.Id, finding.OrgId, new { scanFindingId });
        }
        // the counts leave false positives out, so every completed scan listing this finding changes
        await results.RecountScansWithAsync(finding.Id, ct);
        await db.SaveChangesAsync(ct);

        return await GetAsync(scanFindingId, ct);
    }

    public async Task<Result<FindingHistory>> HistoryAsync(Guid scanFindingId, CancellationToken ct)
    {
        var row = await Rows().FirstOrDefaultAsync(r => r.Seen.Id == scanFindingId, ct);
        if (row is null)
        {
            return Error.NotFound("Finding");
        }

        var entries = await (
                from sf in db.ScanFindings.AsNoTracking()
                join s in db.Scans.AsNoTracking() on sf.ScanId equals s.Id
                where sf.FindingId == row.Finding.Id && s.Status == ScanStatus.Completed
                orderby s.FinishedAt descending
                select new FindingHistoryEntry(s.Id, s.FinishedAt ?? sf.DetectedAt, sf.Status, sf.Severity, sf.ValidationStatus))
            .ToListAsync(ct);

        var f = row.Finding;
        return new FindingHistory(f.Id, f.FirstSeenAt, f.LastSeenAt, f.IsFalsePositive, f.FalsePositiveReason, f.FalsePositiveMarkedAt, entries);
    }

    public async Task<Result<CompareResponse>> CompareAsync(Guid scanId, Guid? otherScanId, CancellationToken ct)
    {
        if (scanId == otherScanId)
        {
            return Error.Validation("with", "Choose two different scans.");
        }

        var scan = await db.Scans.AsNoTracking().FirstOrDefaultAsync(s => s.Id == scanId, ct);
        if (scan is null)
        {
            return Error.NotFound("Scan");
        }

        var projectId = scan.ProjectId;
        var other = otherScanId is null
            ? await db.Scans.AsNoTracking()
                .Where(s => s.ProjectId == projectId && s.Status == ScanStatus.Completed && s.FinishedAt < scan.FinishedAt)
                .OrderByDescending(s => s.FinishedAt)
                .FirstOrDefaultAsync(ct)
            : await db.Scans.AsNoTracking().FirstOrDefaultAsync(s => s.Id == otherScanId && s.ProjectId == projectId, ct);
        if (other is null)
        {
            if (otherScanId is not null)
            {
                return Error.NotFound("Scan");
            }
            return scan.Status == ScanStatus.Completed
                ? Error.Conflict("no_previous_scan", "This is the first completed scan, so there is nothing to compare it with.")
                : Error.Conflict("scan_not_completed", "Only completed scans can be compared.");
        }

        Scan[] scans = [scan, other];
        if (scans.Any(s => s.Status != ScanStatus.Completed))
        {
            return Error.Conflict("scan_not_completed", "Only completed scans can be compared.");
        }

        var authorizationIds = scans.Select(s => s.AuthorizationId).ToList();
        if (await db.ScanAuthorizations.Where(a => authorizationIds.Contains(a.Id)).Select(a => a.Hostname).Distinct().CountAsync(ct) > 1)
        {
            // everything on the old site would show up as fixed
            return Error.Conflict("scans_on_different_domains", "The project's domain changed between these scans, so they can't be compared.");
        }

        var older = scans.MinBy(s => s.FinishedAt)!;
        var newer = scans.MaxBy(s => s.FinishedAt)!;

        var olderRows = await PresentAsync(older.Id, ct);
        var newerRows = await PresentAsync(newer.Id, ct);
        var olderIds = olderRows.Select(r => r.FindingId).ToHashSet();
        var newerIds = newerRows.Select(r => r.FindingId).ToHashSet();

        // not open in the older scan, but fixed there or listed before it: it came back, a regression
        var onlyNewer = newerRows.Where(r => !olderIds.Contains(r.FindingId)).ToList();
        var onlyNewerIds = onlyNewer.Select(r => r.FindingId).ToList();
        var seenEarlier = (await (
                from sf in db.ScanFindings.AsNoTracking()
                join s in db.Scans.AsNoTracking() on sf.ScanId equals s.Id
                where s.ProjectId == projectId && s.Status == ScanStatus.Completed && s.FinishedAt <= older.FinishedAt
                      && onlyNewerIds.Contains(sf.FindingId)
                select sf.FindingId)
            .Distinct()
            .ToListAsync(ct)).ToHashSet();

        return new CompareResponse(
            older.Id, newer.Id, older.FinishedAt, newer.FinishedAt,
            New: onlyNewer.Where(r => r.Status != FindingStatus.Reopened && !seenEarlier.Contains(r.FindingId)).ToList(),
            Fixed: olderRows.Where(r => !newerIds.Contains(r.FindingId)).ToList(),
            Persistent: newerRows.Where(r => olderIds.Contains(r.FindingId)).ToList(),
            Reopened: onlyNewer.Where(r => r.Status == FindingStatus.Reopened).ToList(),
            Regression: onlyNewer.Where(r => r.Status != FindingStatus.Reopened && seenEarlier.Contains(r.FindingId)).ToList());
    }

    private Task<List<FindingListItem>> PresentAsync(Guid scanId, CancellationToken ct) =>
        Rows().Where(r => r.Seen.ScanId == scanId && r.Seen.Status != FindingStatus.Fixed)
            .OrderByDescending(SeverityRank)
            .ThenBy(r => r.Seen.Title)
            .ThenBy(r => r.Seen.Id) // ties would otherwise move between pages
            .Select(ToListItem)
            .ToListAsync(ct);

    private IQueryable<Row> Rows() =>
        from sf in db.ScanFindings.AsNoTracking()
        join f in db.Findings.AsNoTracking() on sf.FindingId equals f.Id
        select new Row { Seen = sf, Finding = f };

    /// <summary>Severity is stored as text, so ordering by the column would be alphabetical. This ranks it.</summary>
    private static readonly Expression<Func<Row, int>> SeverityRank = r =>
        r.Seen.Severity == Severity.Critical ? 4
        : r.Seen.Severity == Severity.High ? 3
        : r.Seen.Severity == Severity.Medium ? 2
        : r.Seen.Severity == Severity.Low ? 1
        : 0;

    private static readonly Expression<Func<Row, FindingListItem>> ToListItem = r => new FindingListItem(
        r.Seen.Id, r.Finding.Id, r.Seen.Title, r.Seen.Severity, r.Seen.Status, r.Finding.TestId, r.Finding.Category,
        r.Finding.Asset, r.Finding.Endpoint, r.Finding.Parameter, r.Seen.Source, r.Seen.ValidationStatus, r.Finding.IsFalsePositive, r.Seen.NotRetested);

    private static FindingDetails ToDetails(Row r, string? owasp) => new(
        r.Seen.Id, r.Finding.Id, r.Seen.ScanId, r.Finding.ProjectId, r.Seen.Title, r.Seen.Severity, r.Seen.Status,
        r.Finding.TestId, r.Finding.Category, owasp, r.Finding.Asset, r.Finding.Endpoint, r.Finding.Parameter,
        r.Seen.HttpMethod, r.Seen.Description, r.Seen.Impact, r.Seen.Remediation,
        r.Seen.Evidence is { } e ? new EvidenceView(e.Request, e.Response, e.Payload, e.Notes, e.ScreenshotUrls) : null,
        r.Seen.Source, r.Seen.ValidationStatus, r.Seen.ValidationNote, r.Finding.IsFalsePositive, r.Finding.FalsePositiveReason,
        r.Finding.FirstSeenAt, r.Finding.LastSeenAt, r.Seen.NotRetested);

    /// <summary>Accepts the snake_case names the API uses elsewhere ("false_positive"), any case.</summary>
    private static bool TryParseAll<TEnum>(string[]? values, out List<TEnum> parsed) where TEnum : struct, Enum
    {
        parsed = [];
        foreach (var value in (values ?? []).SelectMany(v => v.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)))
        {
            if (!Enum.TryParse<TEnum>(value.Replace("_", ""), ignoreCase: true, out var item) || !Enum.IsDefined(item))
            {
                return false;
            }
            parsed.Add(item);
        }
        return true;
    }
}
