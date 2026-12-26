namespace Penloop.Api.Features.Reports;

/// <summary>PDF reports, built in the background.</summary>
public static class ReportsFeature
{
    public static IServiceCollection AddReportsFeature(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<ReportOptions>(configuration.GetSection(ReportOptions.Section));
        services.AddSingleton<ReportStorage>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<ReportGenerator>();

        return services;
    }

    public static void MapReportsFeature(this IEndpointRouteBuilder app)
    {
        app.MapReportEndpoints();
    }
}
