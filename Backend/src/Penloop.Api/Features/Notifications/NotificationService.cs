using Microsoft.EntityFrameworkCore;
using Penloop.Domain.Notifications;
using Penloop.Infrastructure.Common;
using Penloop.Infrastructure.Persistence;

namespace Penloop.Api.Features.Notifications;

/// <summary>The signed-in user's own notifications. Another user's notification id is simply not found.</summary>
public sealed class NotificationService(AppDbContext db, ICurrentUser user, TimeProvider clock) : INotificationService
{
    private Guid UserId => user.UserId ?? throw new InvalidOperationException("No signed-in user.");

    public async Task<NotificationList> ListAsync(bool unreadOnly, PageQuery page, CancellationToken ct)
    {
        var mine = db.Notifications.AsNoTracking().Where(n => n.UserId == UserId);
        var unread = await mine.CountAsync(n => n.ReadAt == null, ct);
        if (unreadOnly)
        {
            mine = mine.Where(n => n.ReadAt == null);
        }

        var items = await mine
            .OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id)
            .Select(n => new NotificationView(n.Id, n.Type, n.Title, n.PayloadJson, n.CreatedAt, n.ReadAt))
            .ToPagedAsync(page, ct);
        return new NotificationList(unread, items);
    }

    public async Task<Result> MarkReadAsync(Guid notificationId, CancellationToken ct)
    {
        var notification = await db.Notifications.FirstOrDefaultAsync(n => n.Id == notificationId && n.UserId == UserId, ct);
        if (notification is null)
        {
            return Error.NotFound("Notification");
        }
        notification.MarkRead(clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Result.Success;
    }

    public async Task MarkAllReadAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        await db.Notifications
            .Where(n => n.UserId == UserId && n.ReadAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(n => n.ReadAt, now), ct);
    }
}
