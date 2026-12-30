using Penloop.Domain.Enums;
using QuestPDF.Drawing;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Penloop.Infrastructure.Services;

public sealed record ReportFinding(
    Guid Id, string Title, Severity Severity, FindingLifecycleState LifecycleState, string AffectedAsset,
    string? Evidence, string Impact, string SuggestedFix, int FirstSeenCycle);

public sealed record ReportSummary(
    int Critical, int High, int Medium, int Low, int New, int StillOpen, int Regressions, int VerifiedClean, string Text);

public sealed record ScanReport(
    Guid ScanId, string Organization, string WebsiteName, string Domain, int CycleNumber, DateTime? StartedAt, DateTime? CompletedAt,
    ReportSummary ExecutiveSummary, IReadOnlyList<string> IncludedScope, IReadOnlyList<string> ExcludedScope,
    IReadOnlyList<ReportFinding> Findings);

/// <summary>Builds the report of one scan: the executive summary and the technical part, as data or as a PDF.</summary>
public sealed class ReportExportService
{
    private const string Ink = "#1C2B33";
    private const string Muted = "#5F6F78";
    private const string Accent = "#0F766E";
    private const string Line = "#DCE3E6";

    private const string LatinFont = "Lato"; // comes with QuestPDF
    private const string ArabicFont = "Noto Naskh Arabic";

    static ReportExportService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        foreach (var name in new[] { "Regular", "Bold" })
        {
            using var font = typeof(ReportExportService).Assembly.GetManifestResourceStream($"NotoNaskhArabic-{name}.ttf")!;
            FontManager.RegisterFontFromStream(font);
        }
    }

    public static ReportSummary Summarize(IReadOnlyCollection<ReportFinding> findings)
    {
        var open = findings.Where(f => f.LifecycleState != FindingLifecycleState.VerifiedClean).ToList();
        int Severe(Severity severity) => open.Count(f => f.Severity == severity);
        int State(FindingLifecycleState state) => findings.Count(f => f.LifecycleState == state);

        var urgent = Severe(Severity.Critical) + Severe(Severity.High);
        var text = open.Count == 0
            ? "The scan did not find any open problem in the tested scope."
            : $"The scan found {Count(open.Count, "open problem")}. "
              + (urgent > 0 ? $"{urgent} of them should be fixed first (critical or high). " : "None of them is critical or high. ")
              + (State(FindingLifecycleState.Regression) is > 0 and var back ? $"{Count(back, "problem")} came back after being fixed. " : "")
              + (State(FindingLifecycleState.VerifiedClean) is > 0 and var clean ? $"{Count(clean, "earlier problem")} confirmed as fixed." : "");

        return new ReportSummary(
            Severe(Severity.Critical), Severe(Severity.High), Severe(Severity.Medium), Severe(Severity.Low),
            State(FindingLifecycleState.New), State(FindingLifecycleState.StillOpen),
            State(FindingLifecycleState.Regression), State(FindingLifecycleState.VerifiedClean), text.Trim());
    }

    public byte[] ToPdf(ScanReport report) => Render(report with
    {
        Organization = Printable(report.Organization),
        WebsiteName = Printable(report.WebsiteName),
        IncludedScope = report.IncludedScope.Select(Printable).ToList(),
        ExcludedScope = report.ExcludedScope.Select(Printable).ToList(),
        Findings = report.Findings.Select(f => f with
        {
            Title = Printable(f.Title), AffectedAsset = Printable(f.AffectedAsset), Evidence = Printable(f.Evidence ?? "")
        }).ToList()
    });

    /// <summary>
    /// QuestPDF refuses the whole document when a font does not have a character. The two fonts cover Latin and
    /// Arabic, and a name or a server header can hold anything else, so the rest becomes "?".
    /// </summary>
    private static string Printable(string text) => string.Concat(text.EnumerateRunes().Select(rune => rune.Value switch
    {
        '\n' or (>= 0x20 and <= 0x7E) or (>= 0xA0 and <= 0x17F and not 0xAD) or (>= 0x0621 and <= 0x0652) or (>= 0x0660 and <= 0x0669)
            or 0x060C or 0x061B or 0x061F or 0x2013 or 0x2014 or 0x2018 or 0x2019 or 0x201C or 0x201D or 0x2026 => rune.ToString(),
        '\r' => "",
        _ => "?"
    }));

    private static byte[] Render(ScanReport report) => Document.Create(document => document.Page(page =>
    {
        page.Size(PageSizes.A4);
        page.Margin(42);
        page.DefaultTextStyle(t => t.FontFamily(LatinFont, ArabicFont).FontSize(10).FontColor(Ink).LineHeight(1.35f));

        page.Header().PaddingBottom(14).BorderBottom(1).BorderColor(Line).PaddingBottom(8).Row(row =>
        {
            row.RelativeItem().Text("PenLoop").Bold().FontSize(13).FontColor(Accent);
            row.RelativeItem().AlignRight().Text($"{report.Domain} - Cycle #{report.CycleNumber}").FontColor(Muted);
        });

        page.Content().Column(column =>
        {
            column.Spacing(10);
            column.Item().Text("Security test report").FontSize(22).Bold();
            column.Item().Text($"{report.WebsiteName}, {report.Organization}. Finished {report.CompletedAt:yyyy-MM-dd HH:mm} UTC.").FontColor(Muted);

            Heading(column, "Executive summary");
            var summary = report.ExecutiveSummary;
            column.Item().Text(summary.Text);
            column.Item().Row(row =>
            {
                row.Spacing(8);
                Box(row, "Critical", summary.Critical, SeverityColor(Severity.Critical));
                Box(row, "High", summary.High, SeverityColor(Severity.High));
                Box(row, "Medium", summary.Medium, SeverityColor(Severity.Medium));
                Box(row, "Low", summary.Low, SeverityColor(Severity.Low));
            });
            column.Item().Text(
                $"New: {summary.New}    Still open: {summary.StillOpen}    Came back: {summary.Regressions}    Verified clean: {summary.VerifiedClean}");

            Heading(column, "Scope");
            column.Item().Text(t => { t.Span("Tested: ").SemiBold(); t.Span(string.Join(", ", report.IncludedScope)); });
            if (report.ExcludedScope.Count > 0)
            {
                column.Item().Text(t => { t.Span("Never touched: ").SemiBold(); t.Span(string.Join(", ", report.ExcludedScope)); });
            }

            Heading(column, "Technical report");
            if (report.Findings.Count == 0)
            {
                column.Item().Text("Nothing to report in this cycle.");
            }
            foreach (var finding in report.Findings)
            {
                column.Item().Element(c => Finding(c, finding));
            }
        });

        page.Footer().AlignCenter().Text(t =>
        {
            t.DefaultTextStyle(s => s.FontSize(8).FontColor(Muted));
            t.Span("Page ");
            t.CurrentPageNumber();
            t.Span(" of ");
            t.TotalPages();
        });
    })).GeneratePdf();

    private static void Finding(IContainer container, ReportFinding finding) =>
        container.BorderLeft(3).BorderColor(SeverityColor(finding.Severity)).PaddingLeft(10).PaddingBottom(6).Column(column =>
        {
            column.Spacing(4);
            column.Item().ShowEntire().Column(top =>
            {
                top.Item().Text(finding.Title).FontSize(12).Bold();
                top.Item().Text($"{finding.Severity} - {StateName(finding.LifecycleState)} - first seen in cycle #{finding.FirstSeenCycle}")
                    .FontColor(Muted).FontSize(9);
                top.Item().Text(finding.AffectedAsset).FontSize(9);
            });
            column.Item().Text(t => { t.Span("Impact: ").SemiBold(); t.Span(finding.Impact); });
            if (!string.IsNullOrEmpty(finding.Evidence))
            {
                column.Item().Background("#F3F6F7").Padding(6).Text(finding.Evidence).FontSize(8);
            }
            column.Item().Text(t => { t.Span("Suggested fix: ").SemiBold(); t.Span(finding.SuggestedFix); });
        });

    private static void Heading(ColumnDescriptor column, string text) =>
        column.Item().PaddingTop(8).Text(text).FontSize(14).Bold().FontColor(Accent);

    private static void Box(RowDescriptor row, string label, int count, string color) =>
        row.RelativeItem().Border(1).BorderColor(Line).Padding(8).Column(c =>
        {
            c.Item().Text(count.ToString()).FontSize(18).Bold().FontColor(color);
            c.Item().Text(label).FontSize(9).FontColor(Muted);
        });

    private static string SeverityColor(Severity severity) => severity switch
    {
        Severity.Critical => "#B42318",
        Severity.High => "#C4500C",
        Severity.Medium => "#94690A",
        _ => "#3B6EA5"
    };

    private static string StateName(FindingLifecycleState state) => state switch
    {
        FindingLifecycleState.New => "New",
        FindingLifecycleState.StillOpen => "Still open",
        FindingLifecycleState.Regression => "Came back",
        _ => "Verified clean"
    };

    private static string Count(int count, string noun) => $"{count} {noun}{(count == 1 ? "" : "s")}";
}
