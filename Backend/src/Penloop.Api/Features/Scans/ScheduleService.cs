using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Penloop.Api.Features.Notifications;
using Penloop.Domain.Notifications;
using Penloop.Domain.Projects;
using Penloop.Domain.Scans;
using Penloop.Domain.Schedules;
using Penloop.Infrastructure.Audit;
using Penloop.Infrastructure.Common;
using Penloop.Infrastructure.Persistence;

namespace Penloop.Api.Features.Scans;

public sealed class ScheduleService(AppDbContext db, TenantContext tenant, AuditTrail audit, TimeProvider clock) : IScheduleService
{
    public async Task<Result<ScheduleResponse?>> GetForProjectAsync(Guid projectId, CancellationToken ct)
    {
        if (!await db.Projects.AnyAsync(p => p.Id == projectId, ct))
        {
            return Error.NotFound("Project");
        }
        var schedule = await db.Schedules.AsNoTracking().FirstOrDefaultAsync(s => s.ProjectId == projectId, ct);
        return Result<ScheduleResponse?>.Ok(schedule is null ? null : ToResponse(schedule));
    }

    public async Task<Result<ScheduleResponse>> CreateAsync(Guid projectId, CreateScheduleRequest request, CancellationToken ct)
    {
        var domain = await db.Domains.AsNoTracking().FirstOrDefaultAsync(d => d.ProjectId == projectId, ct);
        if (domain is null)
        {
            return Error.NotFound("Project");
        }
        if (!domain.IsVerified)
        {
            return Error.Forbidden("domain_not_verified", "Verify the domain before scheduling scans.");
        }

        var now = clock.GetUtcNow();
        if (!await db.ScanAuthorizations.AnyAsync(a => a.ProjectId == projectId && a.RevokedAt == null && a.ExpiresAt > now, ct))
        {
            return Error.Forbidden("no_active_authorization", "Sign an authorization before scheduling scans.");
        }
        if (await db.Schedules.AnyAsync(s => s.ProjectId == projectId, ct))
        {
            return Error.Conflict("schedule_exists", "This project already has a schedule. Change it instead.");
        }

        var schedule = Schedule.Create(tenant.RequiredOrgId, projectId, request.Frequency,
            request.FirstRunAt ?? Schedule.NextAfter(now, request.Frequency), tenant.RequiredUserId, now);
        db.Schedules.Add(schedule);
        audit.Add("schedule.created", "schedule", schedule.Id, schedule.OrgId, new { projectId, frequency = request.Frequency.ToString(), schedule.NextRunAt });

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsDuplicateKey())
        {
            return Error.Conflict("schedule_exists", "This project already has a schedule. Change it instead.");
        }
        return ToResponse(schedule);
    }

    public async Task<Result<ScheduleResponse>> UpdateAsync(Guid scheduleId, UpdateScheduleRequest request, CancellationToken ct)
    {
        var schedule = await db.Schedules.FirstOrDefaultAsync(s => s.Id == scheduleId, ct);
        if (schedule is null)
        {
            return Error.NotFound("Schedule");
        }

        var now = clock.GetUtcNow();
        if (request.Frequency is not null || request.NextRunAt is not null)
        {
            schedule.Change(request.Frequency ?? schedule.Frequency, request.NextRunAt, now);
        }
        if (request.IsActive == false)
        {
            schedule.Pause();
        }
        else if (request.IsActive == true && !schedule.IsActive)
        {
            schedule.Resume(now);
        }

        audit.Add("schedule.updated", "schedule", schedule.Id, schedule.OrgId, request);
        await db.SaveChangesAsync(ct);
        return ToResponse(schedule);
    }

    public async Task<Result> DeleteAsync(Guid scheduleId, CancellationToken ct)
    {
        var schedule = await db.Schedules.FirstOrDefaultAsync(s => s.Id == scheduleId, ct);
        if (schedule is null)
        {
            return Error.NotFound("Schedule");
        }
        db.Schedules.Remove(schedule);
        audit.Add("schedule.deleted", "schedule", schedule.Id, schedule.OrgId, new { schedule.ProjectId });
        await db.SaveChangesAsync(ct);
        return Result.Success;
    }

    internal static ScheduleResponse ToResponse(Schedule s) =>
        new(s.Id, s.ProjectId, s.Frequency, s.IsActive, s.NextRunAt, s.LastRunAt, s.LastRunOutcome, s.LastRunMessage, s.LastScanId);
}

/// <summary>
/// Runs every minute (Hangfire). For each due schedule it goes through the same ScanGate as the
/// start button: an expired authorization, a changed domain or a used-up monthly limit skips the
/// run and tells the organization's managers why.
/// </summary>
public sealed class ScheduleRunner(
    AppDbContext db,
    ScanGate gate,
    AuditTrail audit,
    UserNotifier notifier,
    IScanNotifier scanNotifier,
    TimeProvider clock,
    ILogger<ScheduleRunner> logger)
{
    private const int BatchSize = 50;

    public async Task RunDueAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var due = await db.Schedules.IgnoreQueryFilters()
            .Where(s => s.IsActive && s.NextRunAt <= now)
            .OrderBy(s => s.NextRunAt)
            .Take(BatchSize)
            .Select(s => s.Id)
            .ToListAsync(ct);

        foreach (var id in due)
        {
            try
            {
                await RunOneAsync(id, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // one broken schedule must not stop the others
                logger.LogError(ex, "Schedule {ScheduleId} could not run", id);
                db.ChangeTracker.Clear();
            }
        }
    }

    private async Task RunOneAsync(Guid scheduleId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var schedule = await db.Schedules.IgnoreQueryFilters().FirstAsync(s => s.Id == scheduleId, ct);
        if (!schedule.IsDue(now))
        {
            return;
        }

        var permit = await gate.CheckAsync(schedule.ProjectId, now, ct);
        Scan? scan = null;
        if (permit.Succeeded)
        {
            scan = Scan.Queue(permit.Value!.Authorization, permit.Value.Methodology.Id, ScanTrigger.Schedule, null, schedule.Id, now);
            db.Scans.Add(scan);
            schedule.RecordRun(ScheduleRunOutcome.Started, null, scan.Id, now);
            audit.AddForSystem("scan.queued", "scan", scan.Id, scan.OrgId, new { scheduleId, trigger = "schedule" });
        }
        else
        {
            schedule.RecordRun(ScheduleRunOutcome.Skipped, permit.Error!.Message, null, now);
            audit.AddForSystem("schedule.skipped", "schedule", schedule.Id, schedule.OrgId, new { reason = permit.Error.Code });
            var project = await db.Projects.IgnoreQueryFilters().AsNoTracking().Where(p => p.Id == schedule.ProjectId).Select(p => p.Name).FirstAsync(ct);
            await notifier.ToOrganizationAsync(schedule.OrgId, NotificationType.ScheduledScanSkipped,
                $"Scheduled scan of {project} skipped: {permit.Error.Message}",
                new { projectId = schedule.ProjectId, scheduleId, reason = permit.Error.Code }, managersOnly: true, ct);
        }

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsDuplicateKey())
        {
            // someone started a scan by hand at the same moment: skip this slot
            db.ChangeTracker.Clear();
            schedule = await db.Schedules.IgnoreQueryFilters().FirstAsync(s => s.Id == scheduleId, ct);
            schedule.RecordRun(ScheduleRunOutcome.Skipped, "A scan of this project was already running.", null, now);
            await db.SaveChangesAsync(ct);
            return;
        }

        if (scan is not null)
        {
            await scanNotifier.ScanChangedAsync(scan.OrgId, scan.ProjectId, scan.Id, scan.Status, scan.Stage, ct);
        }
    }
}
