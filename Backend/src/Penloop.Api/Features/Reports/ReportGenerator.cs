using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Penloop.Domain.Findings;
using Penloop.Domain.Methodology;
using Penloop.Domain.Projects;
using Penloop.Domain.Reports;
using Penloop.Domain.Scans;
using Penloop.Infrastructure.Persistence;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Penloop.Api.Features.Reports;

/// <summary>Everything the PDF shows, loaded before rendering so the layout code has no database calls.</summary>
public sealed record ReportData(
    Report Report,
    Scan Scan,
    string ProjectName,
    string Hostname,
    IReadOnlyList<string> InScope,
    IReadOnlyList<string> OutOfScope,
    string MethodologyVersion,
    string? ExpertSummary,
    IReadOnlyList<ReportFinding> Findings,
    int FixedSincePrevious);

public sealed record ReportFinding(
    string Title, Severity Severity, FindingStatus? Status, string TestId, string Category, string Asset, string Endpoint,
    string? Parameter, string? HttpMethod, string? Description, string? Impact, string? Remediation, string? EvidenceRequest,
    string? EvidenceResponse, FindingSource Source, ValidationStatus Validation, bool NotRetested);

/// <summary>
/// Builds the PDF in the background (Hangfire job). Runs without a tenant, so it reads by ids with
/// the tenant filter off; the download endpoint is where the organization is checked.
/// </summary>
public sealed class ReportGenerator(
    AppDbContext db,
    ReportStorage storage,
    IEnumerable<IReportReadyHandler> readyHandlers,
    TimeProvider clock,
    ILogger<ReportGenerator> logger)
{
    static ReportGenerator()
    {
        // Community license: free for organizations under the revenue limit in QuestPDF's terms.
        // The team has to confirm this applies to them (TBD) before production.
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public async Task GenerateAsync(Guid reportId, CancellationToken ct)
    {
        var report = await db.Reports.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.Id == reportId, ct);
        if (report is null || report.Status != ReportStatus.Pending)
        {
            return; // deleted, or a newer request already built it
        }

        try
        {
            var data = await LoadAsync(report, ct);
            var pdf = ReportDocument.Render(data, clock.GetUtcNow());
            var path = storage.RelativePathFor(report);
            var size = await storage.WriteAsync(path, pdf, ct);
            report.MarkReady(path, size, clock.GetUtcNow());
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Report {ReportId} failed", reportId);
            report.MarkFailed("The report could not be generated. Try again; if it keeps failing, contact support.", clock.GetUtcNow());
        }

        await db.SaveChangesAsync(ct);
        foreach (var handler in readyHandlers)
        {
            await handler.OnReportFinishedAsync(report.Id, ct);
        }
    }

    internal async Task<ReportData> LoadAsync(Report report, CancellationToken ct)
    {
        var scan = await db.Scans.IgnoreQueryFilters().AsNoTracking().FirstAsync(s => s.Id == report.ScanId, ct);
        var project = await db.Projects.IgnoreQueryFilters().AsNoTracking().FirstAsync(p => p.Id == scan.ProjectId, ct);
        var authorization = await db.ScanAuthorizations.IgnoreQueryFilters().AsNoTracking().FirstAsync(a => a.Id == scan.AuthorizationId, ct);
        var version = await db.MethodologyVersions.AsNoTracking().Where(v => v.Id == scan.MethodologyVersionId).Select(v => v.Version).FirstAsync(ct);

        var rows = await (
                from sf in db.ScanFindings.IgnoreQueryFilters().AsNoTracking()
                join f in db.Findings.IgnoreQueryFilters().AsNoTracking() on sf.FindingId equals f.Id
                where sf.ScanId == scan.Id
                select new { sf, f })
            .ToListAsync(ct);

        // An expert report shows what the expert kept: false positives are left out.
        var present = rows
            .Where(r => r.sf.Status != FindingStatus.Fixed && !r.f.IsFalsePositive && r.sf.ValidationStatus != ValidationStatus.FalsePositive)
            .Where(r => report.Kind == ReportKind.Automated || r.sf.ValidationStatus == ValidationStatus.Confirmed)
            .OrderByDescending(r => r.sf.Severity)
            .ThenBy(r => r.sf.Title)
            .Select(r => new ReportFinding(r.sf.Title, r.sf.Severity, r.sf.Status, r.f.TestId, r.f.Category, r.f.Asset, r.f.Endpoint,
                r.f.Parameter, r.sf.HttpMethod, r.sf.Description, r.sf.Impact, r.sf.Remediation,
                r.sf.Evidence?.Request, r.sf.Evidence?.Response, r.sf.Source, r.sf.ValidationStatus, r.sf.NotRetested))
            .ToList();

        var expertSummary = report.ExpertRequestId is { } requestId
            ? await db.ExpertRequests.IgnoreQueryFilters().AsNoTracking().Where(r => r.Id == requestId).Select(r => r.FinalSummary).FirstOrDefaultAsync(ct)
            : null;

        return new ReportData(report, scan, project.Name, authorization.Hostname, authorization.InScope, authorization.OutOfScope, version,
            expertSummary, present, rows.Count(r => r.sf.Status == FindingStatus.Fixed));
    }
}

/// <summary>Told when a report is ready or failed (notifications, in Phase 8).</summary>
public interface IReportReadyHandler
{
    Task OnReportFinishedAsync(Guid reportId, CancellationToken ct);
}

/// <summary>The PDF layout. Plain and readable: a cover, a summary table, then one block per finding.</summary>
internal static class ReportDocument
{
    private const int EvidenceMaxChars = 2500;

    private static readonly Dictionary<Severity, string> SeverityColors = new()
    {
        [Severity.Critical] = "#9B1C1C",
        [Severity.High] = "#C2410C",
        [Severity.Medium] = "#B45309",
        [Severity.Low] = "#1D4ED8",
        [Severity.Info] = "#4B5563"
    };

    public static byte[] Render(ReportData data, DateTimeOffset generatedAt) =>
        Document.Create(container => container.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(40);
            page.DefaultTextStyle(t => t.FontSize(10).FontColor("#1F2937"));

            page.Header().Column(header =>
            {
                header.Item().Row(row =>
                {
                    row.RelativeItem().Text(data.Report.Kind == ReportKind.ExpertReview ? "Security assessment – expert review" : "Security scan report")
                        .FontSize(16).SemiBold();
                    row.ConstantItem(160).AlignRight().Text(data.Hostname).FontSize(10).FontColor("#6B7280");
                });
                header.Item().PaddingTop(4).LineHorizontal(1).LineColor("#E5E7EB");
            });

            page.Content().PaddingTop(12).Column(col =>
            {
                col.Spacing(10);
                Overview(col, data, generatedAt);
                Summary(col, data);
                if (!string.IsNullOrWhiteSpace(data.ExpertSummary))
                {
                    col.Item().Text("Expert summary").FontSize(13).SemiBold();
                    col.Item().Text(data.ExpertSummary);
                }
                Findings(col, data);
            });

            page.Footer().Row(row =>
            {
                row.RelativeItem().Text("Confidential – for the client organization only. Evidence is masked.").FontSize(8).FontColor("#6B7280");
                row.ConstantItem(80).AlignRight().Text(t =>
                {
                    t.DefaultTextStyle(s => s.FontSize(8).FontColor("#6B7280"));
                    t.CurrentPageNumber();
                    t.Span(" / ");
                    t.TotalPages();
                });
            });
        })).GeneratePdf();

    private static void Overview(ColumnDescriptor col, ReportData data, DateTimeOffset generatedAt)
    {
        col.Item().Table(table =>
        {
            table.ColumnsDefinition(c =>
            {
                c.ConstantColumn(130);
                c.RelativeColumn();
            });

            void Line(string label, string value)
            {
                table.Cell().PaddingVertical(2).Text(label).FontColor("#6B7280");
                table.Cell().PaddingVertical(2).Text(value);
            }

            Line("Project", data.ProjectName);
            Line("Domain", data.Hostname);
            Line("In scope", string.Join(", ", data.InScope));
            Line("Out of scope", data.OutOfScope.Count == 0 ? "–" : string.Join(", ", data.OutOfScope));
            Line("Test profile", data.Scan.Profile.ToString());
            Line("Methodology", data.MethodologyVersion);
            Line("Scan started", data.Scan.StartedAt?.ToString("yyyy-MM-dd HH:mm 'UTC'") ?? "–");
            Line("Scan finished", data.Scan.FinishedAt?.ToString("yyyy-MM-dd HH:mm 'UTC'") ?? "–");
            Line("Report generated", generatedAt.ToString("yyyy-MM-dd HH:mm 'UTC'"));
            Line("Baseline", data.Scan.IsBaseline ? "Yes – first completed scan of this domain" : "No");
        });
    }

    private static void Summary(ColumnDescriptor col, ReportData data)
    {
        col.Item().PaddingTop(6).Text("Summary").FontSize(13).SemiBold();
        col.Item().Table(table =>
        {
            table.ColumnsDefinition(c =>
            {
                for (var i = 0; i < 8; i++)
                {
                    c.RelativeColumn();
                }
            });

            string[] headers = ["Critical", "High", "Medium", "Low", "Info", "New", "Fixed", "Regression"];
            foreach (var h in headers)
            {
                table.Cell().Background("#F3F4F6").Padding(4).AlignCenter().Text(h).SemiBold().FontSize(9);
            }

            var bySeverity = data.Findings.GroupBy(f => f.Severity).ToDictionary(g => g.Key, g => g.Count());
            int[] values =
            [
                bySeverity.GetValueOrDefault(Severity.Critical), bySeverity.GetValueOrDefault(Severity.High),
                bySeverity.GetValueOrDefault(Severity.Medium), bySeverity.GetValueOrDefault(Severity.Low),
                bySeverity.GetValueOrDefault(Severity.Info),
                data.Findings.Count(f => f.Status == FindingStatus.New), data.FixedSincePrevious,
                data.Findings.Count(f => f.Status == FindingStatus.Regression)
            ];
            foreach (var v in values)
            {
                table.Cell().BorderBottom(1).BorderColor("#E5E7EB").Padding(4).AlignCenter().Text(v.ToString());
            }
        });
    }

    private static void Findings(ColumnDescriptor col, ReportData data)
    {
        col.Item().PaddingTop(6).Text($"Findings ({data.Findings.Count})").FontSize(13).SemiBold();
        if (data.Findings.Count == 0)
        {
            col.Item().Text("No open findings in this scan.").Italic();
            return;
        }

        var number = 0;
        foreach (var f in data.Findings)
        {
            number++;
            col.Item().EnsureSpace(120).Border(1).BorderColor("#E5E7EB").Padding(8).Column(block =>
            {
                block.Spacing(4);
                block.Item().Row(row =>
                {
                    row.RelativeItem().Text($"{number}. {f.Title}").SemiBold();
                    row.ConstantItem(70).AlignRight().Background(SeverityColors[f.Severity]).PaddingHorizontal(4)
                        .Text(f.Severity.ToString().ToUpperInvariant()).FontColor(Colors.White).FontSize(8).SemiBold();
                });
                block.Item().Text(t =>
                {
                    t.DefaultTextStyle(s => s.FontSize(9).FontColor("#4B5563"));
                    t.Span($"{f.HttpMethod} {f.Asset}{f.Endpoint}".Trim());
                    if (f.Parameter is not null)
                    {
                        t.Span($"   parameter: {f.Parameter}");
                    }
                    t.Span($"   test: {f.TestId} ({f.Category})");
                    if (StatusLabel(f) is { } status)
                    {
                        t.Span($"   {status}");
                    }
                    if (f.Source == FindingSource.Manual)
                    {
                        t.Span("   added by expert");
                    }
                });
                Section(block, "Description", f.Description);
                Section(block, "Impact", f.Impact);
                Section(block, "Remediation", f.Remediation);
                Evidence(block, "Request", f.EvidenceRequest);
                Evidence(block, "Response", f.EvidenceResponse);
            });
        }
    }

    /// <summary>"persistent" alone would read as "checked and still there", which is not what happened.</summary>
    internal static string? StatusLabel(ReportFinding f) =>
        f.Status is not { } status ? null
        : f.NotRetested ? $"{status.ToString().ToLowerInvariant()}, not retested in this scan"
        : status.ToString().ToLowerInvariant();

    private static void Section(ColumnDescriptor block, string title, string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }
        block.Item().Text(title).SemiBold().FontSize(9);
        block.Item().Text(text);
    }

    private static void Evidence(ColumnDescriptor block, string title, string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }
        var clipped = text.Length > EvidenceMaxChars ? text[..EvidenceMaxChars] + "\n[shortened in the PDF]" : text;
        block.Item().Text($"Evidence – {title.ToLowerInvariant()}").SemiBold().FontSize(9);
        block.Item().Background("#F9FAFB").Padding(4).Text(clipped).FontSize(8); // built-in font only: servers may have no system fonts
    }
}
