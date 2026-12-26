namespace Penloop.Api.Features.Scans;

public sealed class ScanOptions
{
    public const string Section = "Scans";

    /// <summary>
    /// Scans an organization may start per calendar month (UTC). Null means no limit.
    /// Plans and subscriptions are outside the MVP, so the real numbers are TBD.
    /// </summary>
    public int? MonthlyLimitPerOrg { get; set; }

    /// <summary>A running scan with no progress for this long is treated as abandoned by its worker.</summary>
    public TimeSpan StaleAfter { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>A worker with no heartbeat for this long is offline (spec: heartbeat every 10–30 s).</summary>
    public TimeSpan WorkerOfflineAfter { get; set; } = TimeSpan.FromSeconds(90);
}
