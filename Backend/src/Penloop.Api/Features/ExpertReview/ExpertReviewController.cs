using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Penloop.Api.Common;

namespace Penloop.Api.Features.ExpertReview;

[ApiController]
[Authorize]
[Route("api/v1")]
public sealed class ExpertReviewController(ExpertReviewService reviews) : ControllerBase
{
    [HttpPost("scans/{scanId:guid}/expert-review")]
    [Authorize(Roles = Roles.Testers)]
    public async Task<ActionResult<ApiResponse<ExpertReviewResponse>>> Create(Guid scanId, RequestReviewRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, ApiResponse.Ok(await reviews.RequestAsync(scanId, request.Brief, ct), "The request was sent."));

    [HttpGet("expert-reviews")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ExpertReviewResponse>>>> List(CancellationToken ct) =>
        Ok(ApiResponse.Ok(await reviews.ListAsync(ct)));
}
