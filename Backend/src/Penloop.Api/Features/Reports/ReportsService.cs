using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Penloop.Api.Common;
using Penloop.Domain.Entities;
using Penloop.Domain.Enums;
using Penloop.Infrastructure.Persistence;
using Penloop.Infrastructure.Services;

namespace Penloop.Api.Features.Reports;

public sealed class ReportsService(PenloopDbContext db, ReportExportService export, CurrentUser user, IOptions<JsonOptions> json)
{
    public async Task<ReportResponse> GetAsync(Guid scanId, CancellationToken ct)
    {
        var path = $"/api/v1/scans/{scanId}/report";
        return new ReportResponse(await BuildAsync(scanId, ct), $"{path}/pdf", $"{path}/json");
    }

    public async Task<ReportFile> PdfAsync(Guid scanId, CancellationToken ct)
    {
        var report = await BuildAsync(scanId, ct);
        return new ReportFile(export.ToPdf(report), "application/pdf", FileName(report, "pdf"));
    }

    public async Task<ReportFile> JsonAsync(Guid scanId, CancellationToken ct)
    {
        var report = await BuildAsync(scanId, ct);
        var options = new JsonSerializerOptions(json.Value.JsonSerializerOptions) { WriteIndented = true };
        return new ReportFile(JsonSerializer.SerializeToUtf8Bytes(report, options), "application/json", FileName(report, "json"));
    }

    /// <summary>For an expert, who belongs to another organization: only scans with a review request.</summary>
    public Task<ScanReport> ForExpertAsync(Guid reviewId, CancellationToken ct) =>
        BuildAsync(db.SecurityScans.Where(s => db.ExpertReviews.Any(r => r.Id == reviewId && r.ScanId == s.Id)), ct);

    private Task<ScanReport> BuildAsync(Guid scanId, CancellationToken ct) =>
        BuildAsync(db.SecurityScans.Where(s => s.Id == scanId && s.Website!.OrganizationId == user.OrganizationId), ct);

    private static async Task<ScanReport> BuildAsync(IQueryable<SecurityScan> scans, CancellationToken ct)
    {
        var scan = await scans.AsNoTracking()
            .Include(s => s.Website!.Scope).Include(s => s.Website!.Organization).Include(s => s.Findings)
            .SingleOrDefaultAsync(ct)
            ?? throw ApiException.NotFound("The scan");
        if (scan.Status != ScanStatus.Completed)
        {
            throw ApiException.Conflict("The report is ready when the scan is completed.");
        }

        var findings = scan.Findings
            .OrderBy(f => f.LifecycleState == FindingLifecycleState.VerifiedClean).ThenBy(f => f.Severity).ThenBy(f => f.Title)
            .Select(f => new ReportFinding(f.Id, f.Title, f.Severity, f.LifecycleState, f.AffectedAsset,
                f.EvidencePayload, f.ImpactSummary, f.SuggestedFix, f.FirstSeenCycle))
            .ToList();

        var website = scan.Website!;
        return new ScanReport(
            scan.Id, website.Organization!.Name, website.Name, website.Domain, scan.CycleNumber, scan.StartedAt, scan.CompletedAt,
            ReportExportService.Summarize(findings), website.Scope?.Included ?? [], website.Scope?.Excluded ?? [], findings);
    }

    private static string FileName(ScanReport report, string extension) => $"penloop-{report.Domain}-cycle-{report.CycleNumber}.{extension}";
}
