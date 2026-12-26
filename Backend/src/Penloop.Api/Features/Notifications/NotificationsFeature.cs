using Penloop.Api.Features.Reports;
using Penloop.Api.Features.Scans;

namespace Penloop.Api.Features.Notifications;

/// <summary>In-app notifications, and what triggers them.</summary>
public static class NotificationsFeature
{
    public static IServiceCollection AddNotificationsFeature(this IServiceCollection services)
    {
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<UserNotifier>();
        services.AddScoped<IScanFinishedHandler, ScanFinishedNotifications>();
        services.AddScoped<IReportReadyHandler, ReportNotifications>();

        return services;
    }

    public static void MapNotificationsFeature(this IEndpointRouteBuilder app)
    {
        app.MapNotificationEndpoints();
    }
}
