using Penloop.Domain.Enums;

namespace Penloop.Domain.Rules;

/// <param name="MaxWebsites">Null means no limit.</param>
/// <param name="RetestsPerCycle">Null means no limit.</param>
/// <param name="AnnualPrice">Dollars per month when the year is paid at once.</param>
public sealed record Plan(
    PlanTier Tier, string Name, int MonthlyPrice, int AnnualPrice,
    int? MaxWebsites, int? RetestsPerCycle, bool WeeklyScans, bool ExpertReviews, IReadOnlyList<string> Features);

/// <summary>The three plans of the pricing screen and the limits the API applies.</summary>
public static class PlanCatalog
{
    public static readonly IReadOnlyList<Plan> All =
    [
        new(PlanTier.Basic, "Basic", 120, 99, 1, 1, false, false,
        [
            "1 verified website", "Monthly automated tests", "PDF and JSON reports", "1 re-test per cycle"
        ]),
        new(PlanTier.Advanced, "Advanced", 350, 299, 5, null, true, false,
        [
            "Up to 5 verified websites", "Weekly automated tests", "Regression tracking", "Unlimited re-tests"
        ]),
        new(PlanTier.ExpertHybrid, "Expert / Hybrid", 899, 799, null, null, true, true,
        [
            "Everything in Advanced", "Unlimited websites", "Review by a human expert"
        ])
    ];

    public static Plan Get(PlanTier tier) => All.First(p => p.Tier == tier);
}
