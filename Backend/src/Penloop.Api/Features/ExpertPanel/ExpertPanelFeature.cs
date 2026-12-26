namespace Penloop.Api.Features.ExpertPanel;

/// <summary>Where an expert works on the requests assigned to them.</summary>
public static class ExpertPanelFeature
{
    public static IServiceCollection AddExpertPanelFeature(this IServiceCollection services)
    {
        services.AddScoped<IExpertPanelService, ExpertPanelService>();

        return services;
    }

    public static void MapExpertPanelFeature(this IEndpointRouteBuilder app)
    {
        app.MapExpertPanelEndpoints();
    }
}
