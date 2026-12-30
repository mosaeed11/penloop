using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Penloop.Api.Common;
using Penloop.Domain.Enums;

namespace Penloop.Api.Features.Findings;

[ApiController]
[Authorize]
[Route("api/v1")]
public sealed class FindingsController(FindingsService findings) : ControllerBase
{
    [HttpGet("scans/{scanId:guid}/findings")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<FindingSummary>>>> List(
        Guid scanId, Severity? severity, [FromQuery(Name = "state")] string? state, CancellationToken ct) =>
        Ok(ApiResponse.Ok(await findings.ListAsync(scanId, severity, ParseState(state), ct)));

    [HttpGet("scans/{scanId:guid}/compare")]
    public async Task<ActionResult<ApiResponse<CompareResponse>>> Compare(Guid scanId, Guid? with, CancellationToken ct) =>
        Ok(ApiResponse.Ok(await findings.CompareAsync(scanId, with, ct)));

    [HttpGet("findings/{findingId:guid}")]
    public async Task<ActionResult<ApiResponse<FindingDetails>>> Get(Guid findingId, CancellationToken ct) =>
        Ok(ApiResponse.Ok(await findings.GetAsync(findingId, ct)));

    [HttpPost("findings/{findingId:guid}/retest")]
    [Authorize(Roles = Roles.Testers)]
    public async Task<ActionResult<ApiResponse<RetestResponse>>> Retest(Guid findingId, CancellationToken ct) =>
        Accepted(ApiResponse.Ok(await findings.RetestAsync(findingId, ct), "The re-test is in the queue."));

    // The query string uses the same names as the JSON: ?state=still_open
    private static FindingLifecycleState? ParseState(string? state)
    {
        if (string.IsNullOrEmpty(state))
        {
            return null;
        }
        return Enum.TryParse<FindingLifecycleState>(state.Replace("_", ""), true, out var value) && Enum.IsDefined(value)
            ? value
            : throw ApiException.BadRequest("state has to be new, still_open, regression or verified_clean.");
    }
}
