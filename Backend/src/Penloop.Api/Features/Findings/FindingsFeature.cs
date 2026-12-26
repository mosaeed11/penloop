namespace Penloop.Api.Features.Findings;

/// <summary>Findings, their history, and comparing two scans.</summary>
public static class FindingsFeature
{
    public static IServiceCollection AddFindingsFeature(this IServiceCollection services)
    {
        services.AddScoped<IFindingService, FindingService>();

        return services;
    }

    public static void MapFindingsFeature(this IEndpointRouteBuilder app)
    {
        app.MapFindingEndpoints();
    }
}
