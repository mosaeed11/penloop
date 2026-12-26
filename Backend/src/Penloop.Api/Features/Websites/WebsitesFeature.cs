namespace Penloop.Api.Features.Websites;

/// <summary>The client's websites ("projects" in the API), domain verification and the signed scan authorization.</summary>
public static class WebsitesFeature
{
    public static IServiceCollection AddWebsitesFeature(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IProjectService, ProjectService>();
        services.Configure<DomainVerificationOptions>(configuration.GetSection(DomainVerificationOptions.Section));
        services.AddSingleton<IDnsTxtLookup, DnsClientTxtLookup>();
        services.AddScoped<IDomainVerificationService, DomainVerificationService>();
        services.AddScoped<IScanAuthorizationService, ScanAuthorizationService>();

        return services;
    }

    public static void MapWebsitesFeature(this IEndpointRouteBuilder app)
    {
        app.MapProjectEndpoints();
        app.MapDomainEndpoints();
    }
}
