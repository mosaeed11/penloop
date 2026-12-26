namespace Penloop.Api.Features.Account;

/// <summary>The account page: profile, two-factor, sessions, and the organization's members.</summary>
public static class AccountFeature
{
    public static IServiceCollection AddAccountFeature(this IServiceCollection services)
    {
        services.AddScoped<IAccountService, AccountService>();
        services.AddScoped<IOrganizationService, OrganizationService>();

        return services;
    }

    public static void MapAccountFeature(this IEndpointRouteBuilder app)
    {
        app.MapAccountEndpoints();
        app.MapOrganizationEndpoints();
    }
}
