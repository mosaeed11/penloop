using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Penloop.Api.Common;

namespace Penloop.Api.Features.Scans;

[ApiController]
[Authorize]
[Route("api/v1")]
public sealed class ScansController(ScansService scans) : ControllerBase
{
    [HttpPost("websites/{websiteId:guid}/scans")]
    [Authorize(Roles = Roles.Testers)]
    public async Task<ActionResult<ApiResponse<ScanResponse>>> Start(Guid websiteId, StartScanRequest? request, CancellationToken ct)
    {
        var scan = await scans.StartAsync(websiteId, (request ?? new StartScanRequest()).Cadence, ct);
        return CreatedAtAction(nameof(Get), new { scanId = scan.Id }, ApiResponse.Ok(scan));
    }

    [HttpGet("websites/{websiteId:guid}/scans")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ScanResponse>>>> History(
        Guid websiteId, CancellationToken ct, int page = 1, int pageSize = 20) =>
        Ok(ApiResponse.Ok(await scans.HistoryAsync(websiteId, page, pageSize, ct)));

    [HttpDelete("websites/{websiteId:guid}/schedule")]
    [Authorize(Roles = Roles.Testers)]
    public async Task<ActionResult<ApiResponse<object>>> StopSchedule(Guid websiteId, CancellationToken ct)
    {
        await scans.StopScheduleAsync(websiteId, ct);
        return Ok(ApiResponse.Done("The repeating scan is off."));
    }

    /// <summary>Call it every few seconds while the scan runs: ProgressPct moves from 0 to 100.</summary>
    [HttpGet("scans/{scanId:guid}")]
    public async Task<ActionResult<ApiResponse<ScanResponse>>> Get(Guid scanId, CancellationToken ct) =>
        Ok(ApiResponse.Ok(await scans.GetAsync(scanId, ct)));

    [HttpPost("scans/{scanId:guid}/cancel")]
    [Authorize(Roles = Roles.Testers)]
    public async Task<ActionResult<ApiResponse<ScanResponse>>> Cancel(Guid scanId, CancellationToken ct) =>
        Ok(ApiResponse.Ok(await scans.CancelAsync(scanId, ct), "The scan was cancelled."));
}
