namespace Penloop.Api.Features.Admin;

/// <summary>The platform admin panel, and the setup commands of a new server.</summary>
public static class AdminFeature
{
    public static IServiceCollection AddAdminFeature(this IServiceCollection services)
    {
        services.AddScoped<IAdminService, AdminService>();
        services.AddScoped<IMethodologyAdminService, MethodologyAdminService>();
        services.AddScoped<PlatformSetup>();

        return services;
    }

    public static void MapAdminFeature(this IEndpointRouteBuilder app)
    {
        app.MapAdminEndpoints();
    }
}
