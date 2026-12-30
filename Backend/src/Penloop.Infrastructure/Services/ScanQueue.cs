using Microsoft.EntityFrameworkCore;
using Penloop.Domain.Entities;
using Penloop.Domain.Enums;
using Penloop.Infrastructure.Persistence;

namespace Penloop.Infrastructure.Services;

public enum QueueResult { Queued, NotVerified, NotAuthorized, AlreadyRunning }

/// <summary>The only place that creates a scan: the start button, a re-test and the schedule all pass the same checks.</summary>
public sealed class ScanQueue(PenloopDbContext db, TimeProvider clock)
{
    /// <param name="website">Loaded with its scope. When it is tracked, anything changed on it is saved together with the scan.</param>
    public async Task<(QueueResult Result, SecurityScan? Scan)> AddAsync(Website website, ScanCadence cadence, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        if (website.VerificationStatus != VerificationStatus.Verified)
        {
            return (QueueResult.NotVerified, null);
        }
        if (!website.CanBeTested(now))
        {
            return (QueueResult.NotAuthorized, null);
        }

        // Clicks at the same moment wait here for each other. Letting them meet at the UNIQUE index makes MySQL
        // report a deadlock now and then.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Websites.FromSql($"SELECT * FROM websites WHERE id = {website.Id} FOR UPDATE").AsNoTracking().SingleOrDefaultAsync(ct);
        if (await db.SecurityScans.AnyAsync(s => s.WebsiteId == website.Id && (s.Status == ScanStatus.Queued || s.Status == ScanStatus.Running), ct))
        {
            db.ChangeTracker.Clear();
            return (QueueResult.AlreadyRunning, null);
        }

        var last = await db.SecurityScans.Where(s => s.WebsiteId == website.Id).MaxAsync(s => (int?)s.CycleNumber, ct) ?? 0;
        var scan = new SecurityScan { WebsiteId = website.Id, CycleNumber = last + 1, Cadence = cadence, CreatedAt = now };
        db.SecurityScans.Add(scan);

        try
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsDuplicate())
        {
            // the UNIQUE index on active_website_id says the same, whoever writes to the table
            db.ChangeTracker.Clear();
            return (QueueResult.AlreadyRunning, null);
        }

        return (QueueResult.Queued, scan);
    }
}
