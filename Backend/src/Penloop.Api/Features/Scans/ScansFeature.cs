namespace Penloop.Api.Features.Scans;

/// <summary>Starting, following and cancelling scans, their history, schedules and live updates.</summary>
public static class ScansFeature
{
    public static IServiceCollection AddScansFeature(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<ScanOptions>(configuration.GetSection(ScanOptions.Section));
        services.AddScoped<ScanGate>();
        services.AddScoped<ScanResults>();
        services.AddScoped<ScanCanceller>();
        services.AddScoped<IScanService, ScanService>();
        services.AddScoped<ScanMaintenance>();
        services.AddScoped<IScheduleService, ScheduleService>();
        services.AddScoped<ScheduleRunner>();
        services.AddSingleton<IScanNotifier, SignalRScanNotifier>();

        return services;
    }

    public static void MapScansFeature(this IEndpointRouteBuilder app)
    {
        app.MapScanEndpoints();
        app.MapScheduleEndpoints();
        // the connection closes when its access token expires, and HubSessions closes it when the session ends
        app.MapHub<ScansHub>(ScansHub.Path, options => options.CloseOnAuthenticationExpiration = true);
    }
}
