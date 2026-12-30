using System.Threading.RateLimiting;
using Microsoft.Extensions.Caching.Memory;
using Penloop.Infrastructure.Security;

namespace Penloop.Api.Common;

public static class RateLimits
{
    public const string Auth = "auth";
    public const string Dns = "dns";
    public const string Invitations = "invitations";

    public static IServiceCollection AddPenloopRateLimits(this IServiceCollection services, IConfiguration config)
    {
        var auth = config.GetValue("RateLimiting:AuthPerMinute", 20);
        var dns = config.GetValue("RateLimiting:DnsPerMinute", 10);

        var invitations = config.GetValue("RateLimiting:InvitationsPerMinute", 10);

        services.AddMemoryCache();
        services.AddSingleton<LoginGuard>();
        return services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(Auth, http => PerMinute(http.Connection.RemoteIpAddress?.ToString(), auth));
            options.AddPolicy(Dns, http => PerMinute(http.User.FindFirst(PenloopClaims.UserId)?.Value, dns));
            options.AddPolicy(Invitations, http => PerMinute(http.User.FindFirst(PenloopClaims.UserId)?.Value, invitations));
        });
    }

    private static RateLimitPartition<string> PerMinute(string? key, int limit) =>
        RateLimitPartition.GetFixedWindowLimiter(key ?? "unknown", _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = limit,
            Window = TimeSpan.FromMinutes(1)
        });
}

/// <summary>Slows down guessing one account's password or 2FA code from many addresses.</summary>
public sealed class LoginGuard(IMemoryCache cache)
{
    private const int MaxFailures = 20;

    public void EnsureAllowed(string email)
    {
        if (cache.TryGetValue(Key(email), out Counter? counter) && counter!.Failures >= MaxFailures)
        {
            throw ApiException.TooMany("Too many failed attempts for this account. Try again in 15 minutes.");
        }
    }

    public void Failed(string email) => Interlocked.Increment(ref cache.GetOrCreate(Key(email), entry =>
    {
        entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(15);
        return new Counter();
    })!.Failures);

    public void Succeeded(string email) => cache.Remove(Key(email));

    private static string Key(string email) => $"login:{email}";

    private sealed class Counter
    {
        public int Failures;
    }
}
