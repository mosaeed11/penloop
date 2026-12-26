using Penloop.Domain.Notifications;
using Penloop.Infrastructure.Common;

namespace Penloop.Api.Features.Notifications;

public sealed record NotificationView(Guid Id, NotificationType Type, string Title, string? PayloadJson, DateTimeOffset CreatedAt, DateTimeOffset? ReadAt);

public sealed record NotificationList(int Unread, PagedResult<NotificationView> Page);

public interface INotificationService
{
    Task<NotificationList> ListAsync(bool unreadOnly, PageQuery page, CancellationToken ct);
    Task<Result> MarkReadAsync(Guid notificationId, CancellationToken ct);
    Task MarkAllReadAsync(CancellationToken ct);
}
