using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Penloop.Infrastructure.Persistence;

namespace Penloop.Api.Features.Auth;

/// <summary>How long sign-in records are kept. 0 keeps them forever, which is the default.</summary>
public sealed class RetentionOptions
{
    public const string Section = "Retention";

    public int LoginAttemptDays { get; set; }

    /// <summary>Counted from the end of the session the token belonged to, not from when the token was used.</summary>
    public int UsedRefreshTokenDays { get; set; }
}

/// <summary>
/// login_attempts and used_refresh_tokens get a row on every sign-in and every refresh and nothing ever
/// removes them. Runs once a day and deletes what is past its retention period.
/// </summary>
public sealed class SignInCleanup(
    AppDbContext db,
    IOptions<RetentionOptions> options,
    IOptions<LoginProtectionOptions> loginProtection,
    TimeProvider clock,
    ILogger<SignInCleanup> logger)
{
    // small batches, so a big first run doesn't lock the table people sign in through
    private const int BatchSize = 2000;

    public async Task RunAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();

        if (options.Value.LoginAttemptDays > 0)
        {
            // never younger than the lockout window, or cleaning up would lift a lockout
            var keep = TimeSpan.FromDays(options.Value.LoginAttemptDays);
            var window = TimeSpan.FromMinutes(loginProtection.Value.WindowMinutes);
            var before = now - (keep > window ? keep : window);
            var deleted = await InBatchesAsync(() =>
                db.LoginAttempts.Where(a => a.CreatedAt < before).OrderBy(a => a.Id).Take(BatchSize).ExecuteDeleteAsync(ct));
            logger.LogInformation("Deleted {Count} login attempts older than {Before}", deleted, before);
        }

        if (options.Value.UsedRefreshTokenDays > 0)
        {
            // While a session can still be refreshed, its old tokens are what exposes a stolen one.
            var before = now.AddDays(-options.Value.UsedRefreshTokenDays);
            var deleted = await InBatchesAsync(() =>
                db.UsedRefreshTokens
                    .Where(t => db.UserSessions.Any(s => s.Id == t.SessionId && (s.ExpiresAt < before || s.RevokedAt < before)))
                    .OrderBy(t => t.TokenHash).Take(BatchSize).ExecuteDeleteAsync(ct));
            logger.LogInformation("Deleted {Count} used refresh tokens of sessions that ended before {Before}", deleted, before);
        }
    }

    private static async Task<int> InBatchesAsync(Func<Task<int>> deleteBatch)
    {
        int total = 0, deleted;
        do
        {
            deleted = await deleteBatch();
            total += deleted;
        }
        while (deleted == BatchSize);
        return total;
    }
}
