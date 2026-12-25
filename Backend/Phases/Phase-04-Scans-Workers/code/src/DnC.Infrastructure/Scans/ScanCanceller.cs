using DnC.Application.Scans;
using DnC.Domain.Scans;
using DnC.Domain.Workers;
using DnC.Infrastructure.Audit;
using DnC.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DnC.Infrastructure.Scans;

/// <summary>
/// Stops the scans of a project whose permission just went away (domain changed, authorization
/// replaced or revoked). It only stages the changes: the caller saves them together with the
/// revocation, so "permission gone" and "scan stopping" are one transaction. If a worker updates
/// the scan in between, the scan's row version makes that save fail instead of losing the cancel.
/// Browsers are told only after the save, with <see cref="PublishAsync"/>.
/// </summary>
public sealed class ScanCanceller(AppDbContext db, AuditTrail audit, IScanNotifier notifier, TimeProvider clock)
{
    private const int MaxAttempts = 3;
    private readonly List<Scan> _changed = [];

    /// <summary>
    /// Runs an operation that stops scans (permission taken away, or a client's cancel), retrying when a
    /// worker saved one of them at the same moment (row version conflict). A stop must not fail just
    /// because the scan was busy: the attempt starts again from fresh data, up to three times. Browsers
    /// are told after the attempt that saved.
    /// </summary>
    public async Task<T> RunWithRetryAsync<T>(Func<Task<T>> attempt, CancellationToken ct)
    {
        for (var tries = 1; ; tries++)
        {
            try
            {
                var result = await attempt();
                await PublishAsync(ct);
                return result;
            }
            catch (DbUpdateConcurrencyException) when (tries < MaxAttempts)
            {
                db.ChangeTracker.Clear();
                _changed.Clear();
            }
        }
    }

    public async Task CancelActiveForProjectAsync(Guid projectId, string reason, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var scans = await db.Scans
            .Where(s => s.ProjectId == projectId
                        && (s.Status == ScanStatus.Queued || s.Status == ScanStatus.Running))
            .ToListAsync(ct);

        foreach (var scan in scans)
        {
            var workerMustStop = scan.RequestCancel(now);
            if (workerMustStop && scan.WorkerId is { } workerId)
            {
                // reaches the worker with its next heartbeat; the worker also sees it on its next progress call
                db.WorkerCommands.Add(WorkerCommand.Create(workerId, WorkerCommandType.StopScan, scan.Id, null, now));
            }

            audit.Add("scan.cancel_requested", "scan", scan.Id, scan.OrgId, new { reason, automatic = true });
            _changed.Add(scan);
        }
    }

    /// <summary>Call after SaveChanges succeeded.</summary>
    public async Task PublishAsync(CancellationToken ct)
    {
        foreach (var scan in _changed)
        {
            await notifier.ScanChangedAsync(scan.OrgId, scan.ProjectId, scan.Id, scan.Status, scan.Stage, ct);
        }
        _changed.Clear();
    }
}
