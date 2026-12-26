using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Penloop.Api.Features.Workers;
using Penloop.Infrastructure.Persistence;

namespace Penloop.Api.Features.Auth;

/// <summary>Registration, sign-in, sessions and tokens.</summary>
public static class AuthFeature
{
    public static IServiceCollection AddAuthFeature(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IEmailVerificationService, EmailVerificationService>();
        services.Configure<RetentionOptions>(configuration.GetSection(RetentionOptions.Section));
        services.AddScoped<SignInCleanup>();

        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.Section));
        services.Configure<LoginProtectionOptions>(configuration.GetSection(LoginProtectionOptions.Section));
        // Emails carry links with tokens in them. A server left on the localhost default would send
        // links that open nothing, and an http one would send the token in the clear.
        services.AddOptions<FrontendOptions>()
            .Bind(configuration.GetSection(FrontendOptions.Section))
            .Validate(o => environment.IsDevelopment() || o.IsPublicHttps, "Frontend:BaseUrl must be the site's public https address.")
            .ValidateOnStart();

        services.AddSingleton<TokenService>();
        services.AddSingleton<MfaLoginTokens>();

        var jwt = configuration.GetSection(JwtOptions.Section).Get<JwtOptions>() ?? new JwtOptions();
        var signingKey = TokenService.CreateSigningKey(jwt.SigningKey);

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddScheme<AuthenticationSchemeOptions, WorkerKeyHandler>(WorkerKeys.Scheme, null)
            .AddJwtBearer(options =>
            {
                // keep claim names as they are in the token ("sub", "sid", "role")
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = signingKey,
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    NameClaimType = JwtRegisteredClaimNames.Name,
                    RoleClaimType = "role",
                    ClockSkew = TimeSpan.FromSeconds(30)
                };

                // A JWT can't be cancelled by itself, so every request checks that its session
                // is still active. That is what makes logout and "sign out all devices" work at once.
                // TODO: cache this lookup for a short time if it shows up in profiling.
                options.Events = new JwtBearerEvents
                {
                    // Browsers can't set headers on a WebSocket, so SignalR sends the token in the
                    // query string. Accepted only on /hubs, never on normal API calls.
                    OnMessageReceived = context =>
                    {
                        var token = context.Request.Query["access_token"];
                        if (!string.IsNullOrEmpty(token) && context.HttpContext.Request.Path.StartsWithSegments("/hubs"))
                        {
                            context.Token = token;
                        }
                        return Task.CompletedTask;
                    },
                    OnTokenValidated = async context =>
                    {
                        var sid = context.Principal?.FindFirst(JwtRegisteredClaimNames.Sid)?.Value;
                        if (!Guid.TryParse(sid, out var sessionId))
                        {
                            context.Fail("Token has no session.");
                            return;
                        }

                        var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                        var now = context.HttpContext.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow();

                        var active = await db.UserSessions.AnyAsync(
                            s => s.Id == sessionId && s.RevokedAt == null && s.ExpiresAt > now,
                            context.HttpContext.RequestAborted);

                        if (!active)
                        {
                            context.Fail("Session was signed out.");
                        }
                    }
                };
            });

        return services;
    }

    public static void MapAuthFeature(this IEndpointRouteBuilder app)
    {
        app.MapAuthEndpoints();
        app.MapEmailVerificationEndpoints();
    }
}
