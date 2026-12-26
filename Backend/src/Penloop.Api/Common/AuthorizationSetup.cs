using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Penloop.Api.Features.Workers;
using Penloop.Infrastructure.Common;
using Penloop.Infrastructure.Identity;

namespace Penloop.Api.Common;

public static class AuthorizationSetup
{
    public static IServiceCollection AddAuthorizationPolicies(this IServiceCollection services)
    {
        services.AddScoped<TenantContext>();

        // Every endpoint needs a signed-in user unless it says .AllowAnonymous().
        // Forgetting RequireAuthorization() on a new endpoint then fails closed, not open.
        services.AddScoped<IAuthorizationHandler, OrgMembershipHandler>();

        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(AuthPolicies.OrgMember, p => p
                .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
                .RequireAuthenticatedUser()
                .AddRequirements(new OrgMembershipRequirement(ManagersOnly: false)))
            .AddPolicy(AuthPolicies.OrgManager, p => p
                .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
                .RequireAuthenticatedUser()
                .AddRequirements(new OrgMembershipRequirement(ManagersOnly: true)))
            .AddPolicy(AuthPolicies.PlatformAdmin, p => p
                .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
                .RequireRole(ApplicationRole.PlatformAdmin))
            .AddPolicy(AuthPolicies.Worker, p => p
                .AddAuthenticationSchemes(WorkerKeys.Scheme)
                .RequireRole(WorkerKeys.Role))
            .AddPolicy(AuthPolicies.Expert, p => p
                .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
                .RequireRole(ApplicationRole.Expert));

        return services;
    }
}
