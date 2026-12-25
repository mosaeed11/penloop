using DnC.Api.Common;
using DnC.Application.Common;
using DnC.Application.Domains;

namespace DnC.Api.Endpoints;

/// <summary>Phase 3: domain verification and the signed authorization (scope).</summary>
public static class DomainEndpoints
{
    /// <summary>Per user: each "check now" makes a real DNS query.</summary>
    public const string DomainCheckRateLimit = "domain-check";

    public static IEndpointRouteBuilder MapDomainEndpoints(this IEndpointRouteBuilder app)
    {
        var project = app.MapGroup("/api/projects/{id:guid}").WithTags("Domain & authorization")
            .RequireAuthorization(AuthPolicies.OrgMember);

        project.MapGet("/verify-domain", async (Guid id, IDomainVerificationService domains, CancellationToken ct) =>
                (await domains.GetInstructionsAsync(id, ct)).ToOk())
            .WithSummary("The TXT record the client has to add (value is null until generated)");

        project.MapPost("/verify-domain", async (Guid id, IDomainVerificationService domains, CancellationToken ct) =>
                (await domains.IssueTokenAsync(id, ct)).ToOk())
            .RequireAuthorization(AuthPolicies.OrgManager)
            .WithSummary("Generate the DNS TXT token. Calling it again replaces the token");

        project.MapPost("/verify-domain/check", async (Guid id, IDomainVerificationService domains, CancellationToken ct) =>
                (await domains.CheckAsync(id, ct)).ToOk())
            .RequireAuthorization(AuthPolicies.OrgManager)
            .RequireRateLimiting(DomainCheckRateLimit)
            .WithSummary("Look the TXT record up now. Every attempt goes to the audit log");

        project.MapPut("/domain", async (Guid id, ChangeDomainRequest request, IDomainVerificationService domains, CancellationToken ct) =>
                (await domains.ChangeDomainAsync(id, request, ct)).ToOk())
            .RequireAuthorization(AuthPolicies.OrgManager)
            .Validate<ChangeDomainRequest>()
            .WithSummary("Change the domain: back to unverified, and the authorization is revoked");

        project.MapGet("/authorization", async (Guid id, IScanAuthorizationService authorizations, CancellationToken ct) =>
            {
                var result = await authorizations.GetActiveAsync(id, ct);
                // null in the body means "no valid authorization, sign a new one" (spec, Phase 3)
                if (!result.Succeeded)
                {
                    return result.Error!.ToProblem();
                }
                return result.Value is null ? Results.Text("null", "application/json") : Results.Ok(result.Value);
            })
            .WithSummary("The active authorization, or null when a new one is needed");

        project.MapGet("/authorizations", async (Guid id, IScanAuthorizationService authorizations, CancellationToken ct) =>
                (await authorizations.HistoryAsync(id, ct)).ToOk())
            .WithSummary("Every authorization ever signed for the project, newest first");

        project.MapPost("/authorization", async (Guid id, SignAuthorizationRequest request, IScanAuthorizationService authorizations, CancellationToken ct) =>
                (await authorizations.SignAsync(id, request, ct)).ToCreated(a => $"/api/projects/{id}/authorization"))
            .RequireAuthorization(AuthPolicies.OrgManager)
            .Validate<SignAuthorizationRequest>()
            .WithSummary("Sign the authorization (scope, profile, rules, expiry). Replaces the previous one");

        project.MapDelete("/authorization", async (Guid id, IScanAuthorizationService authorizations, CancellationToken ct) =>
                (await authorizations.RevokeAsync(id, ct)).ToNoContent())
            .RequireAuthorization(AuthPolicies.OrgManager)
            .WithSummary("Revoke the active authorization. Running scans are stopped");

        return app;
    }
}
