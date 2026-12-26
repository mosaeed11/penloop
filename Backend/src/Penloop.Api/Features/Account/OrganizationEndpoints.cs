using Penloop.Api.Common;
using Penloop.Api.Features.Auth;
using Penloop.Domain.Organizations;

namespace Penloop.Api.Features.Account;

/// <summary>
/// The team inside an organization (the "members" part of the account page), and joining by invitation.
/// </summary>
public static class OrganizationEndpoints
{
    public static IEndpointRouteBuilder MapOrganizationEndpoints(this IEndpointRouteBuilder app)
    {
        var org = app.MapGroup("/api/v1/organization").WithTags("Organization members").RequireAuthorization(AuthPolicies.OrgMember);

        org.MapGet("/members", async (IOrganizationService svc, CancellationToken ct) => Results.Ok(await svc.MembersAsync(ct)))
            .WithSummary("Everyone in the organization with their role");
        org.MapPatch("/members/{userId:guid}", async (Guid userId, ChangeMemberRoleRequest request, IOrganizationService svc, CancellationToken ct) =>
                (await svc.ChangeRoleAsync(userId, request, ct)).ToOk())
            .RequireAuthorization(AuthPolicies.OrgManager)
            .Validate<ChangeMemberRoleRequest>()
            .WithSummary("admin or member. The owner's role can't change, and nobody changes their own");
        org.MapDelete("/members/{userId:guid}", async (Guid userId, IOrganizationService svc, CancellationToken ct) =>
                (await svc.RemoveMemberAsync(userId, ct)).ToNoContent())
            .WithSummary("Managers remove members; anyone but the owner can remove themselves (leave). Their sessions end");

        org.MapGet("/invitations", async (IOrganizationService svc, CancellationToken ct) => Results.Ok(await svc.InvitationsAsync(ct)))
            .RequireAuthorization(AuthPolicies.OrgManager)
            .WithSummary("Invitations not yet accepted, revoked or expired");
        org.MapPost("/members/invite", async (InviteMemberRequest request, IOrganizationService svc, CancellationToken ct) =>
                (await svc.InviteAsync(request, ct)).ToOk())
            .RequireAuthorization(AuthPolicies.OrgManager)
            .RequireRateLimiting(AuthEndpoints.RateLimitPolicy)
            .Validate<InviteMemberRequest>()
            .WithSummary("Emails a join link that works for 7 days. Inviting the same email again replaces the old link");
        org.MapDelete("/invitations/{id:guid}", async (Guid id, IOrganizationService svc, CancellationToken ct) =>
                (await svc.RevokeInvitationAsync(id, ct)).ToNoContent())
            .RequireAuthorization(AuthPolicies.OrgManager)
            .WithSummary("The link stops working");

        // The person opening the link has no account yet.
        var join = app.MapGroup("/api/v1/invitations").WithTags("Organization members").AllowAnonymous()
            .RequireRateLimiting(AuthEndpoints.RateLimitPolicy);
        join.MapPost("/preview", async (InvitationTokenRequest request, IOrganizationService svc, CancellationToken ct) =>
                (await svc.PreviewAsync(request.Token, ct)).ToOk())
            .Validate<InvitationTokenRequest>()
            .WithSummary("Organization, email and role for the join page. The token goes in the body so it stays out of logs");
        join.MapPost("/accept", async (AcceptInvitationRequest request, IOrganizationService svc, HttpContext http, CancellationToken ct) =>
                (await svc.AcceptAsync(request, http.Connection.RemoteIpAddress?.ToString(), ct)).ToOk())
            .Validate<AcceptInvitationRequest>()
            .WithSummary("Creates the account with the invited email and role. Sign in afterwards. 409 email_registered: sign in and use /join");

        // Signed in, but not an OrgMember yet: that is what this call changes.
        app.MapPost("/api/v1/invitations/join", async (JoinWithAccountRequest request, IOrganizationService svc, CancellationToken ct) =>
                (await svc.JoinWithAccountAsync(request, ct)).ToOk())
            .WithTags("Organization members")
            .RequireAuthorization()
            .RequireRateLimiting(AuthEndpoints.RateLimitPolicy)
            .Validate<JoinWithAccountRequest>()
            .WithSummary("Joins with the account you are signed in to. It must be the invited email and have no organization");

        return app;
    }
}
