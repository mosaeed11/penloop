using DnC.Application.Scans;
using DnC.Domain.Scans;
using DnC.Infrastructure.Audit;
using DnC.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DnC.Infrastructure.Scans;

/// <summary>
/// Runs every minute (Hangfire). Cleans up after workers that crashed or lost the network:
/// a running scan nobody is working on goes back to the queue, and a scan stuck in Cancelling
/// is marked cancelled. Without this, one dead worker would block its project forever, because
/// a project can have only one active scan.
/// </summary>
public sealed class ScanMaintenance(
    AppDbContext db,
    AuditTrail audit,
    IScanNotifier notifier,
    IOptions<ScanOptions> options,
    TimeProvider clock,
    ILogger<ScanMaintenance> logger)
{
    public async Task RunAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var staleBefore = now - options.Value.StaleAfter;
        var offlineBefore = now - options.Value.WorkerOfflineAfter;

        var stuck = await (
                from s in db.Scans.IgnoreQueryFilters()
                where (s.Status == ScanStatus.Running || s.Status == ScanStatus.Cancelling)
                join w in db.Workers on s.WorkerId equals w.Id into ws
                from w in ws.DefaultIfEmpty()
                where s.LastProgressAt < staleBefore
                      || w == null || w.DisabledAt != null || w.LastHeartbeatAt == null || w.LastHeartbeatAt < offlineBefore
                select s)
            .Take(100)
            .ToListAsync(ct);

        foreach (var scan in stuck)
        {
            var workerId = scan.WorkerId;
            if (scan.Status == ScanStatus.Cancelling)
            {
                scan.ConfirmCancelled(now);
                audit.AddForSystem("scan.cancelled", "scan", scan.Id, scan.OrgId, new { reason = "worker_gone", workerId });
            }
            else
            {
                var requeued = scan.ReturnToQueue(now);
                audit.AddForSystem(requeued ? "scan.requeued" : "scan.failed", "scan", scan.Id, scan.OrgId,
                    new { reason = requeued ? "worker_gone" : "too_many_attempts", workerId, scan.Attempts });
            }

            if (workerId is { } id && await db.Workers.FirstOrDefaultAsync(w => w.Id == id, ct) is { } worker)
            {
                worker.ReleaseScan(scan.Id);
            }
        }

        if (stuck.Count == 0)
        {
            return;
        }

        await db.SaveChangesAsync(ct);
        logger.LogWarning("Recovered {Count} scans whose worker stopped responding", stuck.Count);
        foreach (var scan in stuck)
        {
            await notifier.ScanChangedAsync(scan.OrgId, scan.ProjectId, scan.Id, scan.Status, scan.Stage, ct);
        }
    }
}
