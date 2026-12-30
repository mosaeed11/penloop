using Microsoft.EntityFrameworkCore;
using Penloop.Api.Common;
using Penloop.Domain.Enums;
using Penloop.Domain.Rules;
using Penloop.Infrastructure.Persistence;

namespace Penloop.Api.Features.Billing;

public sealed class BillingService(PenloopDbContext db, CurrentUser user)
{
    public static IReadOnlyList<PlanResponse> Plans { get; } = PlanCatalog.All
        .Select(p => new PlanResponse(p.Tier, p.Name, p.MonthlyPrice, p.AnnualPrice, p.MaxWebsites, p.RetestsPerCycle, p.WeeklyScans, p.Features))
        .ToList();

    /// <summary>
    /// Changes the plan. No money is taken: there is no payment provider yet. When there is one, this has to
    /// move to its webhook, after the payment is confirmed.
    /// </summary>
    public async Task<SubscriptionResponse> SubscribeAsync(SubscribeRequest request, CancellationToken ct)
    {
        var organizationId = user.OrganizationId;
        var plan = PlanCatalog.Get(request.PlanTier);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // the same lock as adding a website, so the count can't change in between
        var organization = await db.Organizations
            .FromSql($"SELECT * FROM organizations WHERE id = {organizationId} FOR UPDATE").SingleAsync(ct);
        var websites = await db.Websites.CountAsync(w => w.OrganizationId == organizationId, ct);
        if (websites > plan.MaxWebsites)
        {
            throw ApiException.Conflict($"The {plan.Name} plan includes {plan.MaxWebsites} and you have {websites} websites. Delete some first.");
        }

        organization.PlanTier = request.PlanTier;
        organization.BillingCycle = request.BillingCycle;
        await db.SaveChangesAsync(ct);

        if (!plan.WeeklyScans)
        {
            await db.Websites.Where(w => w.OrganizationId == organizationId && w.ScanCadence == ScanCadence.Weekly)
                .ExecuteUpdateAsync(s => s.SetProperty(w => w.ScanCadence, ScanCadence.Monthly), ct);
        }
        await transaction.CommitAsync(ct);

        return new SubscriptionResponse(plan.Tier, request.BillingCycle,
            request.BillingCycle == BillingCycle.Annual ? plan.AnnualPrice : plan.MonthlyPrice);
    }
}
