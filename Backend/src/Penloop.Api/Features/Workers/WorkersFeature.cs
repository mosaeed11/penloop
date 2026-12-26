namespace Penloop.Api.Features.Workers;

/// <summary>The API the scanning workers use, with their own key.</summary>
public static class WorkersFeature
{
    public static IServiceCollection AddWorkersFeature(this IServiceCollection services)
    {
        services.AddScoped<WorkerContext>();
        services.AddScoped<WorkerRegistry>();
        services.AddScoped<IWorkerApi, WorkerApi>();

        return services;
    }

    public static void MapWorkersFeature(this IEndpointRouteBuilder app)
    {
        app.MapWorkerEndpoints();
    }
}
