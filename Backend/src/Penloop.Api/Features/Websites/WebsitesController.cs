using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Penloop.Api.Common;

namespace Penloop.Api.Features.Websites;

[ApiController]
[Authorize]
[Route("api/v1/websites")]
public sealed class WebsitesController(WebsitesService websites) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<WebsiteSummary>>>> List(CancellationToken ct) =>
        Ok(ApiResponse.Ok(await websites.ListAsync(ct)));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<WebsiteDetails>>> Get(Guid id, CancellationToken ct) =>
        Ok(ApiResponse.Ok(await websites.GetAsync(id, ct)));

    [HttpPost]
    [Authorize(Roles = Roles.Managers)]
    public async Task<ActionResult<ApiResponse<WebsiteDetails>>> Add(AddWebsiteRequest request, CancellationToken ct)
    {
        var website = await websites.AddAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = website.Id }, ApiResponse.Ok(website));
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = Roles.Managers)]
    public async Task<ActionResult<ApiResponse<object>>> Delete(Guid id, CancellationToken ct)
    {
        await websites.DeleteAsync(id, ct);
        return Ok(ApiResponse.Done("The website was deleted."));
    }

    [HttpPost("{id:guid}/verify-dns")]
    [Authorize(Roles = Roles.Managers)]
    [EnableRateLimiting(RateLimits.Dns)]
    public async Task<ActionResult<ApiResponse<WebsiteDetails>>> VerifyDns(Guid id, CancellationToken ct)
    {
        var (website, message) = await websites.VerifyDnsAsync(id, ct);
        return Ok(ApiResponse.Ok(website, message));
    }

    [HttpPut("{id:guid}/scope")]
    [Authorize(Roles = Roles.Managers)]
    public async Task<ActionResult<ApiResponse<WebsiteDetails>>> SaveScope(Guid id, SaveScopeRequest request, CancellationToken ct) =>
        Ok(ApiResponse.Ok(await websites.SaveScopeAsync(id, request, ct), request.Authorize ? "Testing is authorized." : "The scope is saved. Testing is off."));
}
