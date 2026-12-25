using System.Net;
using DnC.Application.Domains;
using DnC.Application.Projects;
using DnC.Domain.Audit;
using DnC.Domain.Authorizations;
using DnC.Domain.Projects;
using DnC.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DnC.Api.Tests;

[Collection(ApiCollection.Name)]
public sealed class DomainAndAuthorizationTests(ApiFactory factory)
{
    [Fact]
    public async Task Token_goes_in_a_txt_record_under_a_subdomain()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewProjectAsync();

        var before = await (await owner.Client.GetAsync($"/api/projects/{project.Id}/verify-domain")).ReadAsync<DomainVerificationInstructions>();
        Assert.Null(before.RecordValue);

        var issued = await (await owner.Client.PostAsync($"/api/projects/{project.Id}/verify-domain", null)).ReadAsync<DomainVerificationInstructions>();

        Assert.Equal("TXT", issued.RecordType);
        Assert.Equal($"_dnc-verify.{project.Domain.Hostname}", issued.RecordName);
        Assert.StartsWith("dnc-verify=", issued.RecordValue);
        Assert.True(issued.RecordValue!.Length > 30);
    }

    [Fact]
    public async Task Changing_the_domain_while_dns_is_being_checked_does_not_verify_the_new_one()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewProjectAsync();
        var instructions = await (await owner.Client.PostAsync($"/api/projects/{project.Id}/verify-domain", null))
            .ReadAsync<DomainVerificationInstructions>();
        factory.Dns.SetTxt(instructions.RecordName, instructions.RecordValue!);

        // the old site's record is right, but the project moves to another site mid-lookup
        var other = ProjectKit.NewDomain();
        factory.Dns.DuringLookup(instructions.RecordName, async () =>
            Assert.Equal(HttpStatusCode.OK, (await owner.Client.PutJsonAsync($"/api/projects/{project.Id}/domain", new ChangeDomainRequest(other))).StatusCode));

        var check = await owner.Client.PostAsync($"/api/projects/{project.Id}/verify-domain/check", null);
        Assert.Equal("domain_changed_during_check", await check.ProblemCodeAsync());

        var after = await (await owner.Client.GetAsync($"/api/projects/{project.Id}/verify-domain")).ReadAsync<DomainVerificationInstructions>();
        Assert.Equal(other, after.Hostname);
        Assert.Equal(DomainStatus.Unverified, after.Status);
        var scan = await owner.Client.PostAsync($"/api/projects/{project.Id}/scans", null);
        Assert.Equal(HttpStatusCode.Forbidden, scan.StatusCode);
    }

    [Fact]
    public async Task Signing_six_times_at_once_leaves_one_authorization_in_force()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewVerifiedProjectAsync(factory);
        var request = await owner.AuthorizationRequestAsync(project.Domain.Hostname);

        var responses = await Task.WhenAll(Enumerable.Range(0, 6)
            .Select(_ => owner.Client.PostJsonAsync($"/api/projects/{project.Id}/authorization", request)));
        Assert.All(responses, r => Assert.True(r.StatusCode is HttpStatusCode.Created or HttpStatusCode.OK or HttpStatusCode.Conflict, r.StatusCode.ToString()));

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.ScanAuthorizations.IgnoreQueryFilters().CountAsync(a => a.ProjectId == project.Id && a.RevokedAt == null));
    }

    [Fact]
    public async Task Malformed_input_is_a_400_not_a_500()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewVerifiedProjectAsync(factory);

        var noScope = await owner.Client.PostAsync($"/api/projects/{project.Id}/authorization",
            new StringContent("""{"profile":"basic","rulesOfEngagement":"x","expiresAt":"2030-01-01T00:00:00Z","policyVersion":"1","accept":true}""",
                System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, noScope.StatusCode);

        var hugePage = await owner.Client.GetAsync("/api/projects?page=2147483647&pageSize=100");
        Assert.Equal(HttpStatusCode.OK, hugePage.StatusCode);
    }

    [Fact]
    public async Task Check_explains_why_it_failed_then_verifies()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewProjectAsync();

        var noToken = await (await owner.Client.PostAsync($"/api/projects/{project.Id}/verify-domain/check", null)).ReadAsync<DomainCheckResponse>();
        Assert.Equal(DomainCheckOutcome.NoTokenIssued, noToken.Outcome);

        var issued = await (await owner.Client.PostAsync($"/api/projects/{project.Id}/verify-domain", null)).ReadAsync<DomainVerificationInstructions>();

        var missing = await (await owner.Client.PostAsync($"/api/projects/{project.Id}/verify-domain/check", null)).ReadAsync<DomainCheckResponse>();
        Assert.Equal(DomainCheckOutcome.RecordNotFound, missing.Outcome);
        Assert.False(missing.Verified);

        factory.Dns.SetTxt(issued.RecordName, "dnc-verify=someone-elses-token");
        var wrong = await (await owner.Client.PostAsync($"/api/projects/{project.Id}/verify-domain/check", null)).ReadAsync<DomainCheckResponse>();
        Assert.Equal(DomainCheckOutcome.WrongValue, wrong.Outcome);

        factory.Dns.SetTxt(issued.RecordName, issued.RecordValue!);
        var ok = await (await owner.Client.PostAsync($"/api/projects/{project.Id}/verify-domain/check", null)).ReadAsync<DomainCheckResponse>();
        Assert.True(ok.Verified);
        Assert.Equal(DomainStatus.Verified, ok.Domain.Status);

        var details = await (await owner.Client.GetAsync($"/api/projects/{project.Id}")).ReadAsync<ProjectDetails>();
        Assert.Equal(NextStep.Authorize, details.NextStep);

        // all four attempts are in the audit log
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var checks = await db.AuditLogs.CountAsync(a => a.Action == "domain.check" && a.OrgId == owner.OrgId);
        Assert.Equal(4, checks);
    }

    [Fact]
    public async Task Dns_failure_is_reported_as_lookup_failed()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewProjectAsync();
        var issued = await (await owner.Client.PostAsync($"/api/projects/{project.Id}/verify-domain", null)).ReadAsync<DomainVerificationInstructions>();
        factory.Dns.Break(issued.RecordName);

        var result = await (await owner.Client.PostAsync($"/api/projects/{project.Id}/verify-domain/check", null)).ReadAsync<DomainCheckResponse>();

        Assert.Equal(DomainCheckOutcome.LookupFailed, result.Outcome);
    }

    [Fact]
    public async Task Authorization_needs_a_verified_domain()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewProjectAsync();
        var request = await owner.AuthorizationRequestAsync(project.Domain.Hostname);

        var response = await owner.Client.PostJsonAsync($"/api/projects/{project.Id}/authorization", request);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("domain_not_verified", await response.ProblemCodeAsync());
    }

    [Fact]
    public async Task Scope_outside_the_verified_domain_is_rejected()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewVerifiedProjectAsync(factory);
        var request = await owner.AuthorizationRequestAsync(project.Domain.Hostname, inScope: [project.Domain.Hostname, "evil.com"]);

        var response = await owner.Client.PostJsonAsync($"/api/projects/{project.Id}/authorization", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Without_explicit_acceptance_or_with_old_terms_nothing_is_signed()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewVerifiedProjectAsync(factory);
        var request = await owner.AuthorizationRequestAsync(project.Domain.Hostname);

        Assert.Equal(HttpStatusCode.BadRequest,
            (await owner.Client.PostJsonAsync($"/api/projects/{project.Id}/authorization", request with { Accept = false })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await owner.Client.PostJsonAsync($"/api/projects/{project.Id}/authorization", request with { PolicyVersion = "old" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await owner.Client.PostJsonAsync($"/api/projects/{project.Id}/authorization", request with { ExpiresAt = DateTimeOffset.UtcNow.AddDays(-1) })).StatusCode);
    }

    [Fact]
    public async Task Signing_stores_the_evidence_and_unlocks_scanning()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewVerifiedProjectAsync(factory);
        var host = project.Domain.Hostname;

        var signed = await owner.AuthorizeAsync(project.Id, host, TestProfile.Advanced,
            inScope: [$"*.{host.ToUpperInvariant()}"], outOfScope: [$"admin.{host}"]);

        Assert.True(signed.IsActive);
        Assert.Equal(owner.UserId, signed.AcceptedBy);
        Assert.Equal([$"*.{host}"], signed.InScope);
        Assert.Equal(TestProfile.Advanced, signed.Profile);

        var current = await (await owner.Client.GetAsync($"/api/projects/{project.Id}/authorization")).ReadAsync<AuthorizationResponse>();
        Assert.Equal(signed.Id, current.Id);

        var details = await (await owner.Client.GetAsync($"/api/projects/{project.Id}")).ReadAsync<ProjectDetails>();
        Assert.Equal(NextStep.StartScan, details.NextStep);
        Assert.Equal(signed.Id, details.Authorization!.Id);
    }

    [Fact]
    public async Task New_scope_replaces_the_old_authorization()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewVerifiedProjectAsync(factory);
        var first = await owner.AuthorizeAsync(project.Id, project.Domain.Hostname);

        var second = await owner.AuthorizeAsync(project.Id, project.Domain.Hostname, inScope: [project.Domain.Hostname]);

        var history = await (await owner.Client.GetAsync($"/api/projects/{project.Id}/authorizations")).ReadAsync<List<AuthorizationResponse>>();
        Assert.Equal(2, history.Count);
        var old = history.Single(a => a.Id == first.Id);
        Assert.False(old.IsActive);
        Assert.Equal(AuthorizationRevokeReason.ReplacedByNewAuthorization, old.RevokedReason);
        Assert.True(history.Single(a => a.Id == second.Id).IsActive);
    }

    [Fact]
    public async Task Changing_the_domain_unverifies_it_and_revokes_the_authorization()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewVerifiedProjectAsync(factory);
        await owner.AuthorizeAsync(project.Id, project.Domain.Hostname);

        var changed = await (await owner.Client.PutJsonAsync($"/api/projects/{project.Id}/domain", new ChangeDomainRequest(ProjectKit.NewDomain())))
            .ReadAsync<ProjectDetails>();

        Assert.Equal(DomainStatus.Unverified, changed.Domain.Status);
        Assert.Null(changed.Authorization);
        Assert.Equal(NextStep.VerifyDomain, changed.NextStep);

        var active = await owner.Client.GetAsync($"/api/projects/{project.Id}/authorization");
        Assert.Equal("null", await active.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Revoke_then_nothing_is_active()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewVerifiedProjectAsync(factory);
        await owner.AuthorizeAsync(project.Id, project.Domain.Hostname);

        Assert.Equal(HttpStatusCode.NoContent, (await owner.Client.DeleteAsync($"/api/projects/{project.Id}/authorization")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.Client.DeleteAsync($"/api/projects/{project.Id}/authorization")).StatusCode);
    }

    [Fact]
    public async Task Another_organization_cannot_touch_the_domain_or_authorization()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewVerifiedProjectAsync(factory);
        var stranger = await factory.NewClientAsync("Other Org");
        var request = await stranger.AuthorizationRequestAsync(project.Domain.Hostname);

        Assert.Equal(HttpStatusCode.NotFound, (await stranger.Client.PostAsync($"/api/projects/{project.Id}/verify-domain", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.Client.PostAsync($"/api/projects/{project.Id}/verify-domain/check", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.Client.PostJsonAsync($"/api/projects/{project.Id}/authorization", request)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.Client.GetAsync($"/api/projects/{project.Id}/authorization")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await stranger.Client.PutJsonAsync($"/api/projects/{project.Id}/domain", new ChangeDomainRequest(ProjectKit.NewDomain()))).StatusCode);
    }

    [Fact]
    public async Task The_audit_log_refuses_updates_and_deletes()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.AuditLogs.Add(AuditLog.Record(ActorType.System, null, null, "test.ledger", "test", null, null, null, DateTimeOffset.UtcNow));
        await db.SaveChangesAsync();

        var update = await Assert.ThrowsAsync<SqlException>(() =>
            db.Database.ExecuteSqlRawAsync("UPDATE audit_logs SET Action = 'tampered' WHERE Action = 'test.ledger'"));
        var delete = await Assert.ThrowsAsync<SqlException>(() =>
            db.Database.ExecuteSqlRawAsync("DELETE FROM audit_logs WHERE Action = 'test.ledger'"));

        Assert.Contains("append only", update.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("append only", delete.Message, StringComparison.OrdinalIgnoreCase);
    }
}
