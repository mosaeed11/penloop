using Penloop.Api.Common;
using Penloop.Infrastructure.Common;

namespace Penloop.Api.Features.Notifications;

/// <summary>Phase 8: in-app notifications, for everyone signed in (clients, experts, admins).</summary>
public static class NotificationEndpoints
{
    public static IEndpointRouteBuilder MapNotificationEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/v1").WithTags("Notifications & account").RequireAuthorization();

        api.MapGet("/notifications", async (bool? unreadOnly, int? page, int? pageSize, INotificationService notifications, CancellationToken ct) =>
                Results.Ok(await notifications.ListAsync(unreadOnly == true, new PageQuery(page, pageSize), ct)))
            .WithSummary("In-app notifications, newest first, with the unread count");

        api.MapPatch("/notifications/{id:guid}/read", async (Guid id, INotificationService notifications, CancellationToken ct) =>
            (await notifications.MarkReadAsync(id, ct)).ToNoContent());

        api.MapPost("/notifications/read-all", async (INotificationService notifications, CancellationToken ct) =>
        {
            await notifications.MarkAllReadAsync(ct);
            return Results.NoContent();
        });

        return app;
    }
}
