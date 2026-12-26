using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Penloop.Api.Features.Reports;
using Penloop.Api.Features.Scans;
using Penloop.Domain.Notifications;
using Penloop.Domain.Reports;
using Penloop.Domain.Scans;
using Penloop.Infrastructure.Identity;
using Penloop.Infrastructure.Persistence;

namespace Penloop.Api.Features.Notifications;

/// <summary>
/// Writes in-app notifications (the only channel in the MVP). Adds rows to the current unit of work;
/// the caller saves. Works without a tenant, so it is safe from background jobs and the worker API.
/// </summary>
public sealed class UserNotifier(AppDbContext db, UserManager<ApplicationUser> users, TimeProvider clock)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public void ToUser(Guid userId, NotificationType type, string title, object? payload = null) =>
        db.Notifications.Add(Notification.Create(userId, type, Clip(title), payload is null ? null : JsonSerializer.Serialize(payload, Json), clock.GetUtcNow()));

    public async Task ToOrganizationAsync(Guid orgId, NotificationType type, string title, object? payload, bool managersOnly, CancellationToken ct)
    {
        var members = await db.OrgMembers.AsNoTracking()
            .Where(m => m.OrgId == orgId)
            .ToListAsync(ct);
        foreach (var member in members.Where(m => !managersOnly || m.CanManage))
        {
            ToUser(member.UserId, type, title, payload);
        }
    }

    public async Task ToRoleAsync(string role, NotificationType type, string title, object? payload)
    {
        foreach (var user in await users.GetUsersInRoleAsync(role))
        {
            ToUser(user.Id, type, title, payload);
        }
    }

    private static string Clip(string title) => title.Length > 200 ? title[..200] : title;
}

/// <summary>Scan finished → tell the organization; regressions get their own notification.</summary>
public sealed class ScanFinishedNotifications(AppDbContext db, UserNotifier notifier) : IScanFinishedHandler
{
    public async Task OnScanFinishedAsync(Guid scanId, CancellationToken ct)
    {
        var scan = await db.Scans.IgnoreQueryFilters().AsNoTracking().FirstAsync(s => s.Id == scanId, ct);
        var project = await db.Projects.IgnoreQueryFilters().AsNoTracking().Where(p => p.Id == scan.ProjectId).Select(p => p.Name).FirstAsync(ct);
        var payload = new { scanId, projectId = scan.ProjectId };

        switch (scan.Status)
        {
            case ScanStatus.Completed:
                await notifier.ToOrganizationAsync(scan.OrgId, NotificationType.ScanCompleted,
                    $"Scan of {project} completed: {scan.Summary.Total} open findings", payload, managersOnly: false, ct);
                if (scan.Summary.Regression > 0)
                {
                    await notifier.ToOrganizationAsync(scan.OrgId, NotificationType.RegressionFound,
                        $"{scan.Summary.Regression} fixed issue(s) came back in {project}", payload, managersOnly: false, ct);
                }
                break;
            case ScanStatus.Failed:
                await notifier.ToOrganizationAsync(scan.OrgId, NotificationType.ScanFailed,
                    $"Scan of {project} failed", payload, managersOnly: true, ct);
                break;
            default:
                return;
        }
        await db.SaveChangesAsync(ct);
    }
}

/// <summary>Report built → tell whoever asked for it; an expert's final report goes to the whole organization.</summary>
public sealed class ReportNotifications(AppDbContext db, UserNotifier notifier) : IReportReadyHandler
{
    public async Task OnReportFinishedAsync(Guid reportId, CancellationToken ct)
    {
        var report = await db.Reports.IgnoreQueryFilters().AsNoTracking().FirstAsync(r => r.Id == reportId, ct);
        var payload = new { reportId, scanId = report.ScanId };

        if (report.Kind == ReportKind.ExpertReview && report.Status == ReportStatus.Ready)
        {
            await notifier.ToOrganizationAsync(report.OrgId, NotificationType.ExpertReviewCompleted,
                "The expert review is complete and the final report is ready", payload, managersOnly: false, ct);
        }
        else if (report.GeneratedBy is { } userId)
        {
            notifier.ToUser(userId, NotificationType.ReportReady,
                report.Status == ReportStatus.Ready ? "Your PDF report is ready" : "Your PDF report could not be generated", payload);
        }
        await db.SaveChangesAsync(ct);
    }
}
