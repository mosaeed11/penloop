using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Penloop.Infrastructure.Persistence;
using Penloop.Infrastructure.Security;

namespace Penloop.Api.Common;

public static class AuthenticationSetup
{
    public static IServiceCollection AddPenloopAuthentication(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme).Configure<IOptions<JwtOptions>>((bearer, jwt) =>
        {
            bearer.MapInboundClaims = false;
            bearer.TokenValidationParameters = new TokenValidationParameters
            {
                ValidIssuer = jwt.Value.Issuer,
                ValidAudience = jwt.Value.Audience,
                IssuerSigningKey = jwt.Value.SigningKey,
                ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                ClockSkew = TimeSpan.FromSeconds(30),
                RoleClaimType = PenloopClaims.Role,
                NameClaimType = PenloopClaims.UserId
            };
            bearer.Events = new JwtBearerEvents { OnTokenValidated = CheckSessionAsync };
        });
        services.AddAuthorization();
        services.AddHttpContextAccessor();
        services.AddScoped<CurrentUser>();
        return services;
    }

    /// <summary>
    /// A token stays valid until it expires, so the session is checked on every request. Signing out,
    /// removing a member or changing a role works at once, not half an hour later.
    /// </summary>
    private static async Task CheckSessionAsync(TokenValidatedContext context)
    {
        var db = context.HttpContext.RequestServices.GetRequiredService<PenloopDbContext>();
        var now = context.HttpContext.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;

        if (!Guid.TryParse(context.Principal!.FindFirstValue(PenloopClaims.SessionId), out var sessionId)
            || !Guid.TryParse(context.Principal!.FindFirstValue(PenloopClaims.UserId), out var userId))
        {
            context.Fail("The token has no session.");
            return;
        }

        var user = await db.UserSessions
            .Where(s => s.Id == sessionId && s.UserId == userId && !s.IsRevoked && s.ExpiresAt > now)
            .Select(s => new { s.User!.Role, s.User.OrganizationId, s.User.IsExpert })
            .FirstOrDefaultAsync(context.HttpContext.RequestAborted);
        if (user is null)
        {
            context.Fail("The session has ended.");
            return;
        }

        context.Principal = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(PenloopClaims.UserId, userId.ToString()),
            new Claim(PenloopClaims.SessionId, sessionId.ToString()),
            new Claim(PenloopClaims.OrganizationId, user.OrganizationId.ToString()),
            new Claim(PenloopClaims.Role, user.Role.ToString()),
            .. user.IsExpert ? new[] { new Claim(PenloopClaims.Role, Roles.Expert) } : []
        ], JwtBearerDefaults.AuthenticationScheme, PenloopClaims.UserId, PenloopClaims.Role));
    }
}
