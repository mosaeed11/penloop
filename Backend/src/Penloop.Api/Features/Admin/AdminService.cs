using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Penloop.Api.Features.ExpertReview;
using Penloop.Api.Features.Notifications;
using Penloop.Api.Features.Scans;
using Penloop.Api.Features.Workers;
using Penloop.Domain.ExpertReviews;
using Penloop.Domain.Methodology;
using Penloop.Domain.Notifications;
using Penloop.Domain.Scans;
using Penloop.Domain.Workers;
using Penloop.Infrastructure.Audit;
using Penloop.Infrastructure.Common;
using Penloop.Infrastructure.Identity;
using Penloop.Infrastructure.Persistence;

namespace Penloop.Api.Features.Admin;

/// <summary>
/// The platform admin's panel. Works across organizations, so every query here turns the tenant
/// filter off on purpose; the PlatformAdmin policy on the endpoints is what guards it.
/// Every change is written to the audit log in the same save.
/// </summary>
public sealed class AdminService(
    AppDbContext db,
    UserManager<ApplicationUser> users,
    ICurrentUser current,
    AuditTrail audit,
    WorkerRegistry workers,
    UserNotifier notifier,
    IScanNotifier scanNotifier,
    IOptions<ScanOptions> scanOptions,
    TimeProvider clock) : IAdminService
{
    private TimeSpan OfflineAfter => scanOptions.Value.WorkerOfflineAfter;

    // ---------- overview ----------

    public async Task<AdminOverview> OverviewAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var onlineSince = now - OfflineAfter;
        var dayAgo = now.AddDays(-1);
        var scans = db.Scans.IgnoreQueryFilters();

        return new AdminOverview(
            await db.Organizations.CountAsync(ct),
            await db.Users.CountAsync(ct),
            await db.Workers.CountAsync(w => w.DisabledAt == null && w.LastHeartbeatAt >= onlineSince, ct),
            await db.Workers.CountAsync(w => w.DisabledAt == null && (w.LastHeartbeatAt == null || w.LastHeartbeatAt < onlineSince), ct),
            await db.Workers.CountAsync(w => w.DisabledAt != null, ct),
            await scans.CountAsync(s => s.Status == ScanStatus.Queued, ct),
            await scans.CountAsync(s => s.Status == ScanStatus.Running || s.Status == ScanStatus.Cancelling, ct),
            await scans.CountAsync(s => s.Status == ScanStatus.Failed && s.FinishedAt >= dayAgo, ct),
            await scans.CountAsync(s => s.Status == ScanStatus.Completed && s.FinishedAt >= dayAgo, ct),
            await db.ExpertRequests.IgnoreQueryFilters().CountAsync(r => r.Status == ExpertRequestStatus.Open, ct),
            await db.MethodologyVersions.Where(v => v.Status == MethodologyStatus.Released)
                .OrderByDescending(v => v.ReleasedAt).Select(v => v.Version).FirstOrDefaultAsync(ct));
    }

    // ---------- workers ----------

    public async Task<IReadOnlyList<WorkerView>> WorkersAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var list = await db.Workers.AsNoTracking().OrderBy(w => w.Name).ToListAsync(ct);
        return list.Select(w => ToView(w, now)).ToList();
    }

    public async Task<Result<WorkerDetails>> WorkerAsync(Guid workerId, CancellationToken ct)
    {
        var worker = await db.Workers.AsNoTracking().FirstOrDefaultAsync(w => w.Id == workerId, ct);
        if (worker is null)
        {
            return Error.NotFound("Worker");
        }

        var scans = await ScanItems(db.Scans.IgnoreQueryFilters().Where(s => s.WorkerId == workerId)).Take(20).ToListAsync(ct);
        var commands = await db.WorkerCommands.AsNoTracking()
            .Where(c => c.WorkerId == workerId)
            .OrderByDescending(c => c.CreatedAt).Take(20)
            .Select(c => new WorkerCommandView(c.Id, c.Type, c.ScanId, c.Status, c.CreatedAt, c.DeliveredAt))
            .ToListAsync(ct);
        return new WorkerDetails(ToView(worker, clock.GetUtcNow()), scans, commands);
    }

    public async Task<Result<WorkerKeyResponse>> RegisterWorkerAsync(RegisterWorkerRequest request, CancellationToken ct)
    {
        if (await db.Workers.AnyAsync(w => w.Name == request.Name.Trim(), ct))
        {
            return Error.Conflict("worker_name_taken", "A worker with this name already exists.");
        }

        // the registry saves; the audit row goes in a second save right after
        Worker worker;
        string key;
        try
        {
            (worker, key) = await workers.RegisterAsync(request.Name, ct);
        }
        catch (DbUpdateException ex) when (ex.IsDuplicateKey())
        {
            return Error.Conflict("worker_name_taken", "A worker with this name already exists.");
        }
        audit.Add("worker.registered", "worker", worker.Id, null, new { worker.Name, keyPrefix = worker.ApiKeyPrefix });
        await db.SaveChangesAsync(ct);
        return new WorkerKeyResponse(worker.Id, worker.Name, key);
    }

    public async Task<Result<WorkerKeyResponse>> RotateWorkerKeyAsync(Guid workerId, CancellationToken ct)
    {
        var worker = await db.Workers.FirstOrDefaultAsync(w => w.Id == workerId, ct);
        if (worker is null)
        {
            return Error.NotFound("Worker");
        }

        var key = workers.RotateKey(worker); // the old key stops working with this save
        audit.Add("worker.key_rotated", "worker", worker.Id, null, new { keyPrefix = worker.ApiKeyPrefix });
        await db.SaveChangesAsync(ct);
        return new WorkerKeyResponse(worker.Id, worker.Name, key);
    }

    public async Task<Result<WorkerView>> WorkerActionAsync(Guid workerId, WorkerActionRequest request, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await TryWorkerActionAsync(workerId, request, ct);
            }
            catch (DbUpdateConcurrencyException) when (attempt < 3)
            {
                // the worker saved its scan at the same moment; read again and repeat
                db.ChangeTracker.Clear();
            }
        }
    }

    private async Task<Result<WorkerView>> TryWorkerActionAsync(Guid workerId, WorkerActionRequest request, CancellationToken ct)
    {
        var worker = await db.Workers.FirstOrDefaultAsync(w => w.Id == workerId, ct);
        if (worker is null)
        {
            return Error.NotFound("Worker");
        }

        var now = clock.GetUtcNow();
        var adminId = current.UserId;
        var scan = worker.CurrentScanId is { } scanId
            ? await db.Scans.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.Id == scanId, ct)
            : null;
        var scanChanged = false;

        switch (request.Action)
        {
            case WorkerAction.StopScan:
                if (scan is null || !scan.IsActive)
                {
                    return Error.Conflict("worker_idle", "This worker is not running a scan.");
                }
                if (scan.RequestCancel(now))
                {
                    db.WorkerCommands.Add(WorkerCommand.Create(worker.Id, WorkerCommandType.StopScan, scan.Id, adminId, now));
                }
                scanChanged = true;
                break;

            case WorkerAction.RestartWorker:
                if (worker.DisabledAt is not null)
                {
                    return Error.Conflict("worker_disabled", "Enable the worker first.");
                }
                // its scan, if any, goes back to the queue when the heartbeats stop (ScanMaintenance)
                db.WorkerCommands.Add(WorkerCommand.Create(worker.Id, WorkerCommandType.RestartWorker, worker.CurrentScanId, adminId, now));
                break;

            case WorkerAction.DisableWorker:
                // The key stops working on the worker's next call, so no command could reach it:
                // its running scan goes straight back to the queue for another worker.
                worker.Disable(now);
                if (scan is { Status: ScanStatus.Running })
                {
                    scan.ReturnToQueue(now);
                    worker.ReleaseScan(scan.Id);
                    scanChanged = true;
                }
                else if (scan is { Status: ScanStatus.Cancelling })
                {
                    scan.ConfirmCancelled(now);
                    worker.ReleaseScan(scan.Id);
                    scanChanged = true;
                }
                break;

            case WorkerAction.EnableWorker:
                worker.Enable();
                break;
        }

        audit.Add($"worker.{ActionName(request.Action)}", "worker", worker.Id, scan?.OrgId,
            new { scanId = scan?.Id, reason = request.Reason });
        await db.SaveChangesAsync(ct);

        if (scanChanged && scan is not null)
        {
            await scanNotifier.ScanChangedAsync(scan.OrgId, scan.ProjectId, scan.Id, scan.Status, scan.Stage, ct);
        }
        return ToView(worker, now);
    }

    // ---------- scans ----------

    public async Task<PagedResult<AdminScanItem>> ScansAsync(AdminScanQuery query, CancellationToken ct)
    {
        var scans = db.Scans.IgnoreQueryFilters();
        if (query.Status is { } status) scans = scans.Where(s => s.Status == status);
        if (query.OrgId is { } orgId) scans = scans.Where(s => s.OrgId == orgId);
        if (query.WorkerId is { } workerId) scans = scans.Where(s => s.WorkerId == workerId);

        return await ScanItems(scans).ToPagedAsync(new PageQuery(query.Page, query.PageSize), ct);
    }

    /// <summary>Newest first. Sorted before the projection: EF can't sort on a constructed record.</summary>
    private IQueryable<AdminScanItem> ScanItems(IQueryable<Scan> scans) =>
        from s in scans.AsNoTracking()
        join o in db.Organizations.AsNoTracking() on s.OrgId equals o.Id
        join p in db.Projects.IgnoreQueryFilters().AsNoTracking() on s.ProjectId equals p.Id
        orderby s.QueuedAt descending, s.Id descending
        select new AdminScanItem(s.Id, s.OrgId, o.Name, s.ProjectId, p.Name, s.Status, s.Stage, s.Trigger, s.WorkerId,
            s.QueuedAt, s.StartedAt, s.FinishedAt, s.FailureReason);

    // ---------- users ----------

    public async Task<PagedResult<AdminUserItem>> UsersAsync(AdminUserQuery query, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var list = db.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            list = list.Where(u => u.Email!.Contains(term) || u.FullName.Contains(term));
        }
        if (!string.IsNullOrWhiteSpace(query.Role))
        {
            var roleName = query.Role.Trim();
            list = list.Where(u => db.UserRoles.Any(ur => ur.UserId == u.Id && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == roleName)));
        }
        if (query.Suspended is { } suspended)
        {
            list = suspended ? list.Where(u => u.LockoutEnd > now) : list.Where(u => u.LockoutEnd == null || u.LockoutEnd <= now);
        }

        var page = await list
            .OrderByDescending(u => u.CreatedAt).ThenBy(u => u.Id)
            .Select(u => new { u.Id, u.FullName, Email = u.Email!, u.TwoFactorEnabled, u.LockoutEnd, u.CreatedAt })
            .ToPagedAsync(new PageQuery(query.Page, query.PageSize), ct);

        var ids = page.Items.Select(u => u.Id).ToList();
        var roles = await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where ids.Contains(ur.UserId) select new { ur.UserId, r.Name })
            .ToListAsync(ct);
        var orgs = await (from m in db.OrgMembers join o in db.Organizations on m.OrgId equals o.Id where ids.Contains(m.UserId) select new { m.UserId, o.Name })
            .ToListAsync(ct);

        var items = page.Items.Select(u => new AdminUserItem(
            u.Id, u.FullName, u.Email,
            orgs.FirstOrDefault(o => o.UserId == u.Id)?.Name,
            roles.Where(r => r.UserId == u.Id).Select(r => r.Name!).Order().ToList(),
            u.TwoFactorEnabled,
            u.LockoutEnd > now,
            u.CreatedAt)).ToList();
        return new PagedResult<AdminUserItem>(items, page.Page, page.PageSize, page.Total);
    }

    public async Task<Result<AdminUserItem>> UpdateUserAsync(Guid userId, UpdateUserRequest request, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return Error.NotFound("User");
        }

        var isSelf = userId == current.UserId;

        // UserManager saves through the same AppDbContext: one transaction keeps the role and
        // lockout changes, the revoked sessions and the audit row together.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var changes = new Dictionary<string, object?>();
        var cutSessions = false;

        if (request.Roles is not null)
        {
            var wanted = request.Roles.Distinct().ToHashSet();
            var held = (await users.GetRolesAsync(user)).ToHashSet();
            if (isSelf && held.Contains(PlatformRoles.PlatformAdmin) && !wanted.Contains(PlatformRoles.PlatformAdmin))
            {
                return Error.Conflict("cannot_demote_self", "You can't remove your own admin role. Ask another admin.");
            }

            var add = wanted.Except(held).ToList();
            var remove = held.Intersect([PlatformRoles.PlatformAdmin, PlatformRoles.Expert]).Except(wanted).ToList();
            if (add.Count > 0) await users.AddToRolesAsync(user, add);
            if (remove.Count > 0)
            {
                await users.RemoveFromRolesAsync(user, remove);
                cutSessions = true; // a token issued with the old role must not keep working
            }
            changes["rolesAdded"] = add;
            changes["rolesRemoved"] = remove;
        }

        if (request.Suspended is { } suspend)
        {
            if (isSelf && suspend)
            {
                return Error.Conflict("cannot_suspend_self", "You can't suspend your own account.");
            }

            if (suspend)
            {
                await users.SetLockoutEnabledAsync(user, true);
                await users.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue);
                await users.UpdateSecurityStampAsync(user); // half-finished MFA sign-ins die too
                cutSessions = true;
            }
            else
            {
                await users.SetLockoutEndDateAsync(user, null);
                await users.ResetAccessFailedCountAsync(user);
            }
            changes["suspended"] = suspend;
        }

        if (cutSessions)
        {
            var now = clock.GetUtcNow();
            foreach (var session in await db.UserSessions.Where(s => s.UserId == userId && s.RevokedAt == null).ToListAsync(ct))
            {
                session.Revoke(now);
            }
        }

        changes["reason"] = request.Reason;
        audit.Add("user.updated", "user", userId, null, changes);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        var page = await UsersAsync(new AdminUserQuery(user.Email, null, null, 1, 50), ct);
        return page.Items.First(u => u.Id == userId);
    }

    // ---------- expert requests ----------

    public async Task<PagedResult<AdminExpertRequestItem>> ExpertRequestsAsync(ExpertRequestStatus? status, PageQuery page, CancellationToken ct)
    {
        var requests = db.ExpertRequests.IgnoreQueryFilters().AsNoTracking();
        if (status is { } s) requests = requests.Where(r => r.Status == s);

        return await (
                from r in requests
                join o in db.Organizations on r.OrgId equals o.Id
                join p in db.Projects.IgnoreQueryFilters() on r.ProjectId equals p.Id
                join e in db.Users on r.AssignedExpertId equals e.Id into experts
                from e in experts.DefaultIfEmpty()
                orderby r.CreatedAt descending, r.Id descending
                select new AdminExpertRequestItem(r.Id, o.Name, p.Name, r.ScanId, r.Status, e != null ? e.FullName : null,
                    r.CreatedAt, r.AssignedAt, r.CompletedAt))
            .ToPagedAsync(page, ct);
    }

    public async Task<Result<ExpertReviewResponse>> ExpertRequestAsync(Guid requestId, CancellationToken ct)
    {
        var request = await db.ExpertRequests.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(r => r.Id == requestId, ct);
        return request is null ? Error.NotFound("Expert request") : await ExpertReviewService.ToResponseAsync(db, request, ct);
    }

    public async Task<Result<ExpertReviewResponse>> AssignExpertAsync(Guid requestId, AssignExpertRequest body, CancellationToken ct)
    {
        var request = await db.ExpertRequests.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.Id == requestId, ct);
        if (request is null)
        {
            return Error.NotFound("Expert request");
        }

        var expert = await users.FindByIdAsync(body.ExpertId.ToString());
        if (expert is null || !await users.IsInRoleAsync(expert, PlatformRoles.Expert))
        {
            return Error.Validation("expertId", "Choose a user with the Expert role.");
        }
        if (await users.IsLockedOutAsync(expert))
        {
            return Error.Validation("expertId", "This expert's account is suspended.");
        }

        var previous = request.AssignedExpertId;
        request.Assign(expert.Id, clock.GetUtcNow()); // throws 409 once the review has started
        audit.Add("expert_request.assigned", "expert_request", request.Id, request.OrgId, new { expertId = expert.Id, previousExpertId = previous });
        notifier.ToUser(expert.Id, NotificationType.ExpertAssigned, "A review was assigned to you", new { expertRequestId = request.Id });
        await db.SaveChangesAsync(ct);

        return await ExpertReviewService.ToResponseAsync(db, request, ct);
    }

    // ---------- audit log ----------

    public async Task<PagedResult<AuditLogView>> AuditLogAsync(AuditQuery query, CancellationToken ct)
    {
        var logs = db.AuditLogs.AsNoTracking();
        if (query.OrgId is { } orgId) logs = logs.Where(l => l.OrgId == orgId);
        if (query.ActorId is { } actorId) logs = logs.Where(l => l.ActorId == actorId);
        if (query.TargetId is { } targetId) logs = logs.Where(l => l.TargetId == targetId);
        if (!string.IsNullOrWhiteSpace(query.Action)) logs = logs.Where(l => l.Action.StartsWith(query.Action.Trim()));
        if (query.From is { } from) logs = logs.Where(l => l.OccurredAt >= from);
        if (query.To is { } to) logs = logs.Where(l => l.OccurredAt < to);

        return await logs
            .OrderByDescending(l => l.OccurredAt).ThenByDescending(l => l.Id)
            .Select(l => new AuditLogView(l.Id, l.OccurredAt, l.ActorType, l.ActorId, l.OrgId, l.Action, l.TargetType, l.TargetId, l.MetadataJson, l.IpAddress))
            .ToPagedAsync(new PageQuery(query.Page, query.PageSize), ct);
    }

    // ---------- helpers ----------

    private WorkerView ToView(Worker w, DateTimeOffset now) =>
        new(w.Id, w.Name, w.ApiKeyPrefix, w.StateAt(now, OfflineAfter), w.LastHeartbeatAt, w.Load, w.CpuPercent, w.MemoryMb, w.Version, w.CurrentScanId, w.CreatedAt);

    private static string ActionName(WorkerAction action) => action switch
    {
        WorkerAction.StopScan => "stop_scan",
        WorkerAction.RestartWorker => "restart",
        WorkerAction.DisableWorker => "disabled",
        WorkerAction.EnableWorker => "enabled",
        _ => action.ToString()
    };
}
