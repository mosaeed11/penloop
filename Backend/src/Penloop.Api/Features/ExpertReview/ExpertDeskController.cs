using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Penloop.Api.Common;
using Penloop.Domain.Enums;

namespace Penloop.Api.Features.ExpertReview;

/// <summary>For PenLoop's experts only (users.is_expert). Clients use ExpertReviewController.</summary>
[ApiController]
[Authorize(Roles = Roles.Expert)]
[Route("api/v1/expert/reviews")]
public sealed class ExpertDeskController(ExpertDeskService desk) : ControllerBase
{
    /// <param name="status">submitted, in_review or completed. Leave it out for all.</param>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ExpertReviewResponse>>>> List(string? status, CancellationToken ct) =>
        Ok(ApiResponse.Ok(await desk.ListAsync(Parse(status), ct)));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<ExpertDeskDetails>>> Get(Guid id, CancellationToken ct) =>
        Ok(ApiResponse.Ok(await desk.GetAsync(id, ct)));

    [HttpPost("{id:guid}/take")]
    public async Task<ActionResult<ApiResponse<ExpertDeskDetails>>> Take(Guid id, CancellationToken ct) =>
        Ok(ApiResponse.Ok(await desk.TakeAsync(id, ct)));

    [HttpPost("{id:guid}/messages")]
    public async Task<ActionResult<ApiResponse<ExpertDeskDetails>>> Write(Guid id, ReviewMessageRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, ApiResponse.Ok(await desk.WriteAsync(id, request.Body, ct)));

    [HttpPost("{id:guid}/complete")]
    public async Task<ActionResult<ApiResponse<ExpertDeskDetails>>> Complete(Guid id, CompleteReviewRequest request, CancellationToken ct) =>
        Ok(ApiResponse.Ok(await desk.CompleteAsync(id, request.FinalNotes, ct), "The review was sent to the client."));

    private static ExpertReviewStatus? Parse(string? status) => status switch
    {
        null or "" => null,
        "submitted" => ExpertReviewStatus.Submitted,
        "in_review" => ExpertReviewStatus.InReview,
        "completed" => ExpertReviewStatus.Completed,
        _ => throw ApiException.BadRequest("Use submitted, in_review or completed.")
    };
}
