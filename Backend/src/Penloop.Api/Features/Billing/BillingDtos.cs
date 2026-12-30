using System.ComponentModel.DataAnnotations;
using Penloop.Domain.Enums;

namespace Penloop.Api.Features.Billing;

/// <summary>Prices are dollars per month. AnnualPrice is the monthly price when the year is paid at once.</summary>
public sealed record PlanResponse(
    PlanTier Tier, string Name, int MonthlyPrice, int AnnualPrice, int? MaxWebsites, int? RetestsPerCycle, bool WeeklyScans,
    bool ExpertReviews, IReadOnlyList<string> Features);

public sealed record SubscribeRequest([Required] PlanTier? PlanTier, [Required] BillingCycle? BillingCycle);

public sealed record SubscriptionResponse(PlanTier PlanTier, BillingCycle BillingCycle, int PricePerMonth);
