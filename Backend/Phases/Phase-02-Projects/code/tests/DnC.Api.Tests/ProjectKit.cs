using System.Net.Http.Json;
using DnC.Application.Auth;
using DnC.Application.Domains;
using DnC.Application.Projects;
using DnC.Domain.Authorizations;

namespace DnC.Api.Tests;

/// <summary>Shortcuts to get a project to a given step: created, verified, authorized.</summary>
public static class ProjectKit
{
    public static string NewDomain() => $"site-{Guid.NewGuid():N}.example.test";

    public static async Task<ProjectDetails> NewProjectAsync(this SignedInUser owner, string? domain = null) =>
        await (await owner.Client.PostJsonAsync("/api/projects", new CreateProjectRequest("Shop", domain ?? NewDomain(), null)))
            .ReadAsync<ProjectDetails>();

    public static async Task<ProjectDetails> NewVerifiedProjectAsync(this SignedInUser owner, ApiFactory factory)
    {
        var project = await owner.NewProjectAsync();
        await owner.VerifyAsync(factory, project.Id);
        return project;
    }

    public static async Task VerifyAsync(this SignedInUser owner, ApiFactory factory, Guid projectId)
    {
        var instructions = await (await owner.Client.PostAsync($"/api/projects/{projectId}/verify-domain", null))
            .ReadAsync<DomainVerificationInstructions>();
        factory.Dns.SetTxt(instructions.RecordName, "v=spf1 -all", instructions.RecordValue!);
        var check = await (await owner.Client.PostAsync($"/api/projects/{projectId}/verify-domain/check", null))
            .ReadAsync<DomainCheckResponse>();
        Assert.True(check.Verified, check.Message);
    }

    public static async Task<AuthorizationResponse> AuthorizeAsync(
        this SignedInUser owner, Guid projectId, string hostname, TestProfile profile = TestProfile.Basic,
        string[]? inScope = null, string[]? outOfScope = null)
    {
        var request = await owner.AuthorizationRequestAsync(hostname, profile, inScope, outOfScope);
        return await (await owner.Client.PostJsonAsync($"/api/projects/{projectId}/authorization", request))
            .ReadAsync<AuthorizationResponse>();
    }

    public static async Task<SignAuthorizationRequest> AuthorizationRequestAsync(
        this SignedInUser owner, string hostname, TestProfile profile = TestProfile.Basic, string[]? inScope = null, string[]? outOfScope = null)
    {
        var legal = await owner.Client.GetFromJsonAsync<LegalVersionResponse>("/api/legal/current");
        return new SignAuthorizationRequest(
            inScope ?? [hostname, $"*.{hostname}"],
            outOfScope ?? [],
            profile,
            "Weekdays 09:00-17:00 only. No denial-of-service tests.",
            DateTimeOffset.UtcNow.AddDays(30),
            legal!.Version,
            Accept: true);
    }

    /// <summary>Project with a verified domain and an active authorization: ready to scan.</summary>
    public static async Task<ProjectDetails> NewScannableProjectAsync(this SignedInUser owner, ApiFactory factory, TestProfile profile = TestProfile.Basic)
    {
        var project = await owner.NewVerifiedProjectAsync(factory);
        await owner.AuthorizeAsync(project.Id, project.Domain.Hostname, profile);
        return await (await owner.Client.GetAsync($"/api/projects/{project.Id}")).ReadAsync<ProjectDetails>();
    }
}
