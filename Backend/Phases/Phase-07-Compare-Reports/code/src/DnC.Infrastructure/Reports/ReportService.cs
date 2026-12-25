using DnC.Application.Common;
using DnC.Application.Findings;
using DnC.Domain.Reports;
using DnC.Domain.Scans;
using DnC.Infrastructure.Audit;
using DnC.Infrastructure.Jobs;
using DnC.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace DnC.Infrastructure.Reports;

/// <summary>Asking for a scan's PDF report and downloading it. The PDF itself is built by <see cref="ReportGenerator"/>.</summary>
public sealed class ReportService(
    AppDbContext db,
    TenantContext tenant,
    IJobQueue jobs,
    ReportStorage storage,
    AuditTrail audit,
    TimeProvider clock) : IReportService
{
    public async Task<Result<ReportStatusResponse>> RequestAsync(Guid scanId, CancellationToken ct)
    {
        var scan = await db.Scans.AsNoTracking().FirstOrDefaultAsync(s => s.Id == scanId, ct);
        if (scan is null)
        {
            return Error.NotFound("Scan");
        }
        if (scan.Status != ScanStatus.Completed)
        {
            return Error.Conflict("scan_not_completed", "A report can be generated once the scan completes.");
        }

        var now = clock.GetUtcNow();

        // The expert's final report replaces the automated one. If building it failed (or its job was lost),
        // this is where it is built again; otherwise the client would be stuck with no final report.
        var expertReport = await db.Reports
            .Where(r => r.ScanId == scanId && r.Kind == ReportKind.ExpertReview)
            .OrderByDescending(r => r.RequestedAt)
            .FirstOrDefaultAsync(ct);
        if (expertReport is not null && expertReport.Status != ReportStatus.Ready)
        {
            if (expertReport.IsBeingBuilt(now))
            {
                return ToResponse(expertReport);
            }
            expertReport.Regenerate(tenant.RequiredUserId, now);
            audit.Add("report.requested", "report", expertReport.Id, expertReport.OrgId, new { scanId, kind = "expert_review", retry = true });
            await db.SaveChangesAsync(ct);
            return await EnqueueAsync(expertReport, ct);
        }

        var report = await db.Reports.FirstOrDefaultAsync(r => r.ScanId == scanId && r.Kind == ReportKind.Automated, ct);
        if (report is not null && report.IsBeingBuilt(now))
        {
            return ToResponse(report); // already being built
        }

        if (report is null)
        {
            report = Report.Request(scan.OrgId, scan.Id, ReportKind.Automated, null, tenant.RequiredUserId, now);
            db.Reports.Add(report);
        }
        else
        {
            report.Regenerate(tenant.RequiredUserId, now);
        }

        audit.Add("report.requested", "report", report.Id, report.OrgId, new { scanId });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsDuplicateKey())
        {
            // two clicks at once; the other request created it
            db.ChangeTracker.Clear();
            report = await db.Reports.AsNoTracking().FirstAsync(r => r.ScanId == scanId && r.Kind == ReportKind.Automated, ct);
            return ToResponse(report);
        }

        return await EnqueueAsync(report, ct);
    }

    private async Task<ReportStatusResponse> EnqueueAsync(Report report, CancellationToken ct)
    {
        var reportId = report.Id;
        jobs.Enqueue<ReportGenerator>(g => g.GenerateAsync(reportId, CancellationToken.None));

        await db.Entry(report).ReloadAsync(ct); // inline jobs (tests) may have finished it already
        return ToResponse(report);
    }

    public async Task<Result<(ReportStatusResponse Status, ReportFile? File)>> DownloadAsync(Guid scanId, CancellationToken ct)
    {
        if (!await db.Scans.AnyAsync(s => s.Id == scanId, ct))
        {
            return Error.NotFound("Scan");
        }

        // the expert's final report, when there is one, replaces the automated one
        var report = await db.Reports.AsNoTracking()
            .Where(r => r.ScanId == scanId)
            .OrderByDescending(r => r.Kind == ReportKind.ExpertReview && r.Status == ReportStatus.Ready)
            .ThenByDescending(r => r.RequestedAt)
            .FirstOrDefaultAsync(ct);
        if (report is null)
        {
            return Error.NotFound("Report");
        }
        if (report.Status != ReportStatus.Ready)
        {
            return (ToResponse(report), null);
        }

        var stream = storage.OpenRead(report.FilePath!);
        if (stream is null)
        {
            return Error.Conflict("report_file_missing", "The report file is missing. Generate it again.");
        }

        audit.Add("report.downloaded", "report", report.Id, report.OrgId, new { scanId });
        await db.SaveChangesAsync(ct);
        return (ToResponse(report), new ReportFile(stream, $"scan-report-{scanId:N}.pdf"));
    }

    internal static ReportStatusResponse ToResponse(Report r) =>
        new(r.Id, r.ScanId, r.Kind, r.Status, r.RequestedAt, r.GeneratedAt, r.SizeBytes, r.FailureReason);
}

/// <summary>Where PDFs live on disk. Paths are built here from ids only, never from client input.</summary>
public sealed class ReportStorage(IOptions<ReportOptions> options, IHostEnvironment environment)
{
    private string Root => Path.GetFullPath(Path.IsPathRooted(options.Value.StoragePath)
        ? options.Value.StoragePath
        : Path.Combine(environment.ContentRootPath, options.Value.StoragePath));

    public string RelativePathFor(Report report) => Path.Combine(report.OrgId.ToString("N"), $"{report.Id:N}.pdf");

    public async Task<long> WriteAsync(string relativePath, byte[] content, CancellationToken ct)
    {
        var full = Resolve(relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        var temp = full + ".tmp";
        await File.WriteAllBytesAsync(temp, content, ct);
        File.Move(temp, full, overwrite: true); // a half-written file is never served
        return content.LongLength;
    }

    public Stream? OpenRead(string relativePath)
    {
        var full = Resolve(relativePath);
        return File.Exists(full) ? new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true) : null;
    }

    private string Resolve(string relativePath)
    {
        var full = Path.GetFullPath(Path.Combine(Root, relativePath));
        if (!full.StartsWith(Root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Report path points outside the reports folder.");
        }
        return full;
    }
}
