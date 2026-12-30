using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Penloop.Api.Common;

namespace Penloop.Api.Features.Account;

[ApiController]
[Authorize]
[Route("api/v1/organization")]
public sealed class OrganizationController(OrganizationService organization) : ControllerBase
{
    [HttpGet("members")]
    public async Task<ActionResult<ApiResponse<MembersResponse>>> Members(CancellationToken ct) =>
        Ok(ApiResponse.Ok(await organization.MembersAsync(ct)));

    [HttpPost("members/invite")]
    [EnableRateLimiting(RateLimits.Invitations)]
    [Authorize(Roles = Roles.Managers)]
    public async Task<ActionResult<ApiResponse<InvitationResponse>>> Invite(InviteMemberRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, ApiResponse.Ok(await organization.InviteAsync(request, ct), "The invitation was sent."));

    [HttpDelete("invitations/{id:guid}")]
    [Authorize(Roles = Roles.Managers)]
    public async Task<ActionResult<ApiResponse<object>>> CancelInvitation(Guid id, CancellationToken ct)
    {
        await organization.CancelInvitationAsync(id, ct);
        return Ok(ApiResponse.Done("The invitation was cancelled."));
    }

    [HttpPatch("members/{id:guid}")]
    [Authorize(Roles = Roles.Managers)]
    public async Task<ActionResult<ApiResponse<object>>> ChangeRole(Guid id, ChangeRoleRequest request, CancellationToken ct)
    {
        await organization.ChangeRoleAsync(id, request.Role, ct);
        return Ok(ApiResponse.Done("The role was changed."));
    }

    [HttpDelete("members/{id:guid}")]
    [Authorize(Roles = Roles.Managers)]
    public async Task<ActionResult<ApiResponse<object>>> Remove(Guid id, CancellationToken ct)
    {
        await organization.RemoveAsync(id, ct);
        return Ok(ApiResponse.Done("The member was removed."));
    }
}
