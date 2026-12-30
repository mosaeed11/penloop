using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Penloop.Api.Common;

namespace Penloop.Api.Features.Billing;

[ApiController]
[Authorize]
[Route("api/v1/billing")]
public sealed class BillingController(BillingService billing) : ControllerBase
{
    /// <summary>Open to everyone: the pricing page is public.</summary>
    [HttpGet("plans")]
    [AllowAnonymous]
    public ActionResult<ApiResponse<IReadOnlyList<PlanResponse>>> Plans() => Ok(ApiResponse.Ok(BillingService.Plans));

    [HttpPost("subscribe")]
    [Authorize(Roles = Roles.Owner)]
    public async Task<ActionResult<ApiResponse<SubscriptionResponse>>> Subscribe(SubscribeRequest request, CancellationToken ct) =>
        Ok(ApiResponse.Ok(await billing.SubscribeAsync(request.PlanTier!.Value, request.BillingCycle!.Value, ct), "The plan was changed."));
}
