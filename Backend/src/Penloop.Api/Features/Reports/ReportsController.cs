using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Penloop.Api.Common;

namespace Penloop.Api.Features.Reports;

[ApiController]
[Authorize]
[Route("api/v1/scans/{scanId:guid}/report")]
public sealed class ReportsController(ReportsService reports) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ApiResponse<ReportResponse>>> Get(Guid scanId, CancellationToken ct) =>
        Ok(ApiResponse.Ok(await reports.GetAsync(scanId, ct)));

    [HttpGet("pdf")]
    public async Task<IActionResult> Pdf(Guid scanId, CancellationToken ct) => Download(await reports.PdfAsync(scanId, ct));

    [HttpGet("json")]
    public async Task<IActionResult> Json(Guid scanId, CancellationToken ct) => Download(await reports.JsonAsync(scanId, ct));

    private FileContentResult Download(ReportFile file) => File(file.Content, file.ContentType, file.Name);
}
