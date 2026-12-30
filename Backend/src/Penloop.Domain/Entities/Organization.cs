using Penloop.Domain.Enums;

namespace Penloop.Domain.Entities;

public class Organization
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Name { get; set; }
    public PlanTier PlanTier { get; set; } = PlanTier.Basic;
    public BillingCycle BillingCycle { get; set; } = BillingCycle.Monthly;
    public DateTime CreatedAt { get; set; }
}
