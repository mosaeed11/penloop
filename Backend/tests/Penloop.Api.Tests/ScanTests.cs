using System.Globalization;
using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Penloop.Api.Features.Scans;
using Penloop.Api.Features.Websites;
using Penloop.Api.Features.Workers;
using Penloop.Domain.Authorizations;
using Penloop.Domain.Findings;
using Penloop.Domain.Scans;
using Penloop.Domain.Workers;
using Penloop.Infrastructure.Common;
using Penloop.Infrastructure.Persistence;

namespace Penloop.Api.Tests;

[Collection(ApiCollection.Name)]
public sealed class ScanTests(ApiFactory factory)
{
    // ---------- starting ----------

    [Fact]
    public async Task Scan_is_refused_with_the_reason_until_domain_and_authorization_are_in_place()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewProjectAsync();

        var unverified = await owner.Client.PostAsync($"/api/v1/websites/{project.Id}/scans", null);
        Assert.Equal(HttpStatusCode.Forbidden, unverified.StatusCode);
        Assert.Equal("domain_not_verified", await unverified.ProblemCodeAsync());

        await owner.VerifyAsync(factory, project.Id);
        var unauthorized = await owner.Client.PostAsync($"/api/v1/websites/{project.Id}/scans", null);
        Assert.Equal(HttpStatusCode.Forbidden, unauthorized.StatusCode);
        Assert.Equal("no_active_authorization", await unauthorized.ProblemCodeAsync());
    }

    [Fact]
    public async Task A_project_has_one_active_scan_at_a_time()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);

        var scan = await owner.StartScanAsync(project.Id);
        Assert.Equal(ScanStatus.Queued, scan.Status);
        Assert.Equal(await LatestReleasedMethodologyAsync(), scan.MethodologyVersion);

        var second = await owner.Client.PostAsync($"/api/v1/websites/{project.Id}/scans", null);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal("scan_already_running", await second.ProblemCodeAsync());

        var details = await (await owner.Client.GetAsync($"/api/v1/websites/{project.Id}")).ReadAsync<ProjectDetails>();
        Assert.Equal(NextStep.WaitForScan, details.NextStep);
        Assert.Equal(scan.Id, details.LastScan!.Id);
    }

    // ---------- the worker side ----------

    [Fact]
    public async Task Worker_gets_only_what_it_needs_and_basic_scans_skip_advanced_tests()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        var scan = await owner.StartScanAsync(project.Id);
        var worker = await TestWorker.RegisterAsync(factory);

        var job = await worker.ClaimAsync(scan.Id);

        Assert.Equal(project.Domain.Hostname, job.Hostname);
        Assert.Equal(TestProfile.Basic, job.Profile);
        Assert.NotEmpty(job.Tests);
        Assert.DoesNotContain(job.Tests, t => t.TestId == "DNC-INJ-001"); // advanced only
        Assert.Equal(ScanStatus.Running, (await owner.GetScanAsync(scan.Id)).Status);
    }

    [Fact]
    public async Task Stages_only_move_forward()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        var scan = await owner.StartScanAsync(project.Id);
        var worker = await TestWorker.RegisterAsync(factory);
        await worker.ClaimAsync(scan.Id);

        await worker.ProgressAsync(scan.Id, ScanStage.Testing);
        var current = await owner.GetScanAsync(scan.Id);
        Assert.Equal(ScanStage.Testing, current.Stage);
        Assert.Equal(60, current.ProgressPercent);

        var back = await worker.Client.PostJsonAsync($"/internal/scans/{scan.Id}/progress", new ProgressRequest(ScanStage.Recon));
        Assert.Equal(HttpStatusCode.Conflict, back.StatusCode);
        Assert.Equal("scan_stage_backwards", await back.ProblemCodeAsync());
    }

    [Fact]
    public async Task Findings_outside_the_signed_scope_are_refused()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        var scan = await owner.StartScanAsync(project.Id);
        var worker = await TestWorker.RegisterAsync(factory);
        await worker.ClaimAsync(scan.Id);

        var outside = await worker.ReportAsync(scan.Id, TestWorker.Finding("someone-else.com", "/login"));
        var unknownTest = await worker.ReportAsync(scan.Id, TestWorker.Finding(project.Domain.Hostname, "/", testId: "NOPE-1"));
        var advanced = await worker.ReportAsync(scan.Id, TestWorker.Finding(project.Domain.Hostname, "/", testId: "DNC-INJ-001"));

        Assert.Equal(HttpStatusCode.BadRequest, outside.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, unknownTest.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, advanced.StatusCode);
    }

    [Fact]
    public async Task Evidence_is_masked_before_it_is_stored()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        var scan = await owner.StartScanAsync(project.Id);
        var worker = await TestWorker.RegisterAsync(factory);
        await worker.ClaimAsync(scan.Id);

        var finding = TestWorker.Finding(project.Domain.Hostname, "/api/v1/me") with
        {
            Evidence = new ReportedEvidence("GET /api/v1/me\nAuthorization: Bearer abc.def.ghi\nCookie: session=secret123", null, null, null, null)
        };
        Assert.Equal(HttpStatusCode.OK, (await worker.ReportAsync(scan.Id, finding)).StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stored = await db.ScanFindings.IgnoreQueryFilters().SingleAsync(f => f.ScanId == scan.Id);
        Assert.DoesNotContain("secret123", stored.Evidence!.Request);
        Assert.DoesNotContain("abc.def.ghi", stored.Evidence.Request);
        Assert.Contains("***MASKED***", stored.Evidence.Request);
    }

    [Fact]
    public async Task Same_finding_twice_in_one_scan_is_counted_once()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        var scan = await owner.StartScanAsync(project.Id);
        var worker = await TestWorker.RegisterAsync(factory);
        await worker.ClaimAsync(scan.Id);
        var host = project.Domain.Hostname;

        // /users/17 and /users/42 are the same endpoint once ids are normalized
        var first = await (await worker.ReportAsync(scan.Id, TestWorker.Finding(host, "/users/17"))).ReadAsync<ReportFindingsResponse>();
        var second = await (await worker.ReportAsync(scan.Id, TestWorker.Finding(host, "/users/42"))).ReadAsync<ReportFindingsResponse>();

        Assert.Equal(1, first.Accepted);
        Assert.Equal(1, second.Duplicates);
    }

    // ---------- results and history ----------

    [Fact]
    public async Task Results_compare_each_scan_with_the_previous_one()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        var host = project.Domain.Hostname;
        var a = TestWorker.Finding(host, "/a", severity: Severity.Critical);
        var b = TestWorker.Finding(host, "/b", severity: Severity.High);
        var c = TestWorker.Finding(host, "/c", severity: Severity.Low);

        var first = await owner.RunScanAsync(factory, project.Id, a, b);
        Assert.True(first.IsBaseline);
        Assert.Equal(1, first.Summary.Critical);
        Assert.Equal(2, first.Summary.New);

        // b fixed, c new, a still there
        var second = await owner.RunScanAsync(factory, project.Id, [a, c], retested: [b]);
        var result = await (await owner.Client.GetAsync($"/api/v1/scans/{second.Id}/result")).ReadAsync<ScanResultResponse>();
        Assert.False(result.IsBaseline);
        Assert.Equal(first.Id, result.PreviousScanId);
        Assert.Equal(1, result.Persistent);
        Assert.Equal("/c", Assert.Single(result.NewFindings).Endpoint);
        Assert.Equal("/b", Assert.Single(result.FixedFindings).Endpoint);
        Assert.Equal(1, result.Summary.Fixed);
        Assert.Equal(0, result.Summary.High); // the fixed one isn't counted as open

        // b comes back: a regression
        var third = await owner.RunScanAsync(factory, project.Id, a, b, c);
        Assert.Equal(1, third.Summary.Regression);
        var thirdResult = await (await owner.Client.GetAsync($"/api/v1/scans/{third.Id}/result")).ReadAsync<ScanResultResponse>();
        Assert.Equal("/b", Assert.Single(thirdResult.Regressions).Endpoint);

        var history = await (await owner.Client.GetAsync($"/api/v1/websites/{project.Id}/scans")).ReadAsync<PagedResult<ScanListItem>>();
        Assert.Equal([third.Id, second.Id, first.Id], history.Items.Select(s => s.Id));
        Assert.True(history.Items[^1].IsBaseline);

        var dashboard = await (await owner.Client.GetAsync("/api/v1/dashboard")).ReadAsync<DashboardResponse>();
        Assert.Equal(1, dashboard.Critical);
        Assert.Equal(1, dashboard.Regressions);
    }

    [Fact]
    public async Task History_can_be_filtered_by_status_and_date()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        var first = await CancelledScanAsync("2026-03-01T00:00:00Z");
        var second = await CancelledScanAsync("2026-03-02T00:00:00Z");
        var third = (await owner.StartScanAsync(project.Id)).Id;
        await QueuedAtAsync(third, "2026-03-03T00:00:00Z");

        Assert.Equal([third, second, first], await HistoryAsync(""));
        Assert.Equal([second, first], await HistoryAsync("?status=cancelled"));
        Assert.Equal([third], await HistoryAsync("?status=queued"));
        Assert.Equal([third, second], await HistoryAsync("?from=2026-03-02T00:00:00Z"));
        Assert.Equal([first], await HistoryAsync("?to=2026-03-02T00:00:00Z")); // to is not included
        Assert.Equal([second], await HistoryAsync("?from=2026-03-02&to=2026-03-03")); // a plain date is a UTC day
        Assert.Equal([second], await HistoryAsync("?from=2026-03-02T02:00:00%2B02:00&to=2026-03-03T02:00:00%2B02:00"));
        Assert.Equal([second], await HistoryAsync("?status=cancelled&from=2026-03-02"));
        Assert.Empty(await HistoryAsync("?status=failed"));

        // total counts what matches, not the whole history
        var page = await PageAsync("?status=cancelled&page=2&pageSize=1");
        Assert.Equal(2, page.Total);
        Assert.Equal(first, Assert.Single(page.Items).Id);

        foreach (var bad in new[] { "?status=done", "?status=1", "?from=yesterday" })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await owner.Client.GetAsync($"/api/v1/websites/{project.Id}/scans{bad}")).StatusCode);
        }

        async Task<Guid> CancelledScanAsync(string queuedAt)
        {
            var scan = await owner.StartScanAsync(project.Id);
            await owner.Client.PostAsync($"/api/v1/scans/{scan.Id}/cancel", null);
            await QueuedAtAsync(scan.Id, queuedAt);
            return scan.Id;
        }

        async Task QueuedAtAsync(Guid scanId, string queuedAt)
        {
            using var scope = factory.Services.CreateScope();
            var changed = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Scans.IgnoreQueryFilters()
                .Where(s => s.Id == scanId)
                .ExecuteUpdateAsync(set => set.SetProperty(s => s.QueuedAt, DateTimeOffset.Parse(queuedAt, CultureInfo.InvariantCulture)));
            Assert.Equal(1, changed);
        }

        async Task<PagedResult<ScanListItem>> PageAsync(string query) =>
            await (await owner.Client.GetAsync($"/api/v1/websites/{project.Id}/scans{query}")).ReadAsync<PagedResult<ScanListItem>>();

        async Task<Guid[]> HistoryAsync(string query) => [.. (await PageAsync(query)).Items.Select(s => s.Id)];
    }

    [Fact]
    public async Task Result_is_not_available_before_completion()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        var scan = await owner.StartScanAsync(project.Id);

        var response = await owner.Client.GetAsync($"/api/v1/scans/{scan.Id}/result");
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    // ---------- cancelling ----------

    [Fact]
    public async Task Cancelling_a_queued_scan_stops_it_at_once()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        var scan = await owner.StartScanAsync(project.Id);

        var cancelled = await (await owner.Client.PostAsync($"/api/v1/scans/{scan.Id}/cancel", null)).ReadAsync<ScanResponse>();

        Assert.Equal(ScanStatus.Cancelled, cancelled.Status);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.Client.PostAsync($"/api/v1/scans/{scan.Id}/cancel", null)).StatusCode);
    }

    [Fact]
    public async Task Cancelling_a_running_scan_asks_the_worker_to_stop_gracefully()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        var scan = await owner.StartScanAsync(project.Id);
        var worker = await TestWorker.RegisterAsync(factory);
        await worker.ClaimAsync(scan.Id);

        var cancelling = await (await owner.Client.PostAsync($"/api/v1/scans/{scan.Id}/cancel", null)).ReadAsync<ScanResponse>();
        Assert.Equal(ScanStatus.Cancelling, cancelling.Status);

        var heartbeat = await (await worker.Client.PostJsonAsync("/internal/workers/heartbeat", new HeartbeatRequest(10, 5, 512, "1.0", scan.Id)))
            .ReadAsync<HeartbeatResponse>();
        var command = Assert.Single(heartbeat.Commands);
        Assert.Equal(WorkerCommandType.StopScan, command.Type);
        Assert.Equal(scan.Id, command.ScanId);

        Assert.True((await worker.ProgressAsync(scan.Id, ScanStage.Testing)).CancelRequested);
        Assert.Equal(HttpStatusCode.NoContent, (await worker.Client.PostAsync($"/internal/scans/{scan.Id}/cancelled", null)).StatusCode);
        Assert.Equal(ScanStatus.Cancelled, (await owner.GetScanAsync(scan.Id)).Status);
    }

    [Fact]
    public async Task A_worker_saving_the_scan_at_the_same_moment_does_not_refuse_a_cancel()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        var scan = await owner.StartScanAsync(project.Id);
        var worker = await TestWorker.RegisterAsync(factory);
        await worker.ClaimAsync(scan.Id);

        factory.Conflicts.Arm(times: 1);
        var response = await owner.Client.PostAsync($"/api/v1/scans/{scan.Id}/cancel", null);

        Assert.Equal(1, factory.Conflicts.Injected);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(ScanStatus.Cancelling, (await response.ReadAsync<ScanResponse>()).Status);
        var heartbeat = await (await worker.Client.PostJsonAsync("/internal/workers/heartbeat", new HeartbeatRequest(null, null, null, null, scan.Id)))
            .ReadAsync<HeartbeatResponse>();
        Assert.Single(heartbeat.Commands); // the attempt that clashed left no second command behind
    }

    // ---------- permission going away stops scans ----------

    public enum PermissionLoss { Revoked, Replaced, DomainChanged }

    [Theory]
    [InlineData(PermissionLoss.Revoked)]
    [InlineData(PermissionLoss.Replaced)]
    [InlineData(PermissionLoss.DomainChanged)]
    public async Task Losing_permission_stops_queued_scans(PermissionLoss loss)
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        var other = await owner.NewScannableProjectAsync(factory);
        var scan = await owner.StartScanAsync(project.Id);
        var untouched = await owner.StartScanAsync(other.Id);

        await LosePermissionAsync(owner, project, loss);

        Assert.Equal(ScanStatus.Cancelled, (await owner.GetScanAsync(scan.Id)).Status);
        Assert.Equal(ScanStatus.Queued, (await owner.GetScanAsync(untouched.Id)).Status);
        await owner.Client.PostAsync($"/api/v1/scans/{untouched.Id}/cancel", null);
    }

    [Theory]
    [InlineData(PermissionLoss.Revoked)]
    [InlineData(PermissionLoss.Replaced)]
    [InlineData(PermissionLoss.DomainChanged)]
    public async Task Losing_permission_stops_running_scans_and_tells_the_worker(PermissionLoss loss)
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        var scan = await owner.StartScanAsync(project.Id);
        var worker = await TestWorker.RegisterAsync(factory);
        await worker.ClaimAsync(scan.Id);

        await LosePermissionAsync(owner, project, loss);

        Assert.Equal(ScanStatus.Cancelling, (await owner.GetScanAsync(scan.Id)).Status);
        var heartbeat = await (await worker.Client.PostJsonAsync("/internal/workers/heartbeat", new HeartbeatRequest(null, null, null, null, scan.Id)))
            .ReadAsync<HeartbeatResponse>();
        Assert.Contains(heartbeat.Commands, c => c.Type == WorkerCommandType.StopScan && c.ScanId == scan.Id);
    }

    [Theory]
    [InlineData(PermissionLoss.Revoked)]
    [InlineData(PermissionLoss.Replaced)]
    [InlineData(PermissionLoss.DomainChanged)]
    public async Task A_worker_saving_the_scan_at_the_same_moment_does_not_block_the_stop(PermissionLoss loss)
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        var scan = await owner.StartScanAsync(project.Id);
        var worker = await TestWorker.RegisterAsync(factory);
        await worker.ClaimAsync(scan.Id);

        factory.Conflicts.Arm(times: 1);
        await LosePermissionAsync(owner, project, loss);

        Assert.Equal(1, factory.Conflicts.Injected);
        Assert.Equal(ScanStatus.Cancelling, (await owner.GetScanAsync(scan.Id)).Status);
    }

    [Fact]
    public async Task Repeated_conflicts_give_up_after_three_tries_and_change_nothing()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        var scan = await owner.StartScanAsync(project.Id);

        factory.Conflicts.Arm(times: 3);
        var response = await owner.Client.DeleteAsync($"/api/v1/websites/{project.Id}/scope");
        factory.Conflicts.Arm(times: 0);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("concurrent_update", await response.ProblemCodeAsync());
        Assert.Equal(ScanStatus.Queued, (await owner.GetScanAsync(scan.Id)).Status);
        Assert.NotEqual("null", await (await owner.Client.GetAsync($"/api/v1/websites/{project.Id}/scope")).Content.ReadAsStringAsync());
        await owner.Client.PostAsync($"/api/v1/scans/{scan.Id}/cancel", null);
    }

    [Fact]
    public async Task A_queued_scan_whose_authorization_was_revoked_never_starts()
    {
        // The race: the scan is queued while the authorization is still active, and the revoke
        // commits without seeing it. Simulated by revoking straight in the database.
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        var scan = await owner.StartScanAsync(project.Id);
        await RevokeBehindTheApisBackAsync(project.Id);

        var worker = await TestWorker.RegisterAsync(factory);
        for (var i = 0; i < 100; i++)
        {
            var claim = await worker.Client.PostAsync("/internal/scans/claim", null);
            if (claim.StatusCode == HttpStatusCode.NoContent)
            {
                break;
            }
            var job = await claim.ReadAsync<ScanJob>();
            Assert.NotEqual(scan.Id, job.ScanId);
            await worker.Client.PostJsonAsync($"/internal/scans/{job.ScanId}/fail", new FailScanRequest("left over"));
        }

        var after = await owner.GetScanAsync(scan.Id);
        Assert.Equal(ScanStatus.Failed, after.Status);
        Assert.Contains("authorization", after.FailureReason);
    }

    [Fact]
    public async Task A_running_scan_whose_authorization_was_revoked_is_told_to_stop_on_its_next_call()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        var scan = await owner.StartScanAsync(project.Id);
        var worker = await TestWorker.RegisterAsync(factory);
        await worker.ClaimAsync(scan.Id);
        await RevokeBehindTheApisBackAsync(project.Id);

        Assert.True((await worker.ProgressAsync(scan.Id, ScanStage.Testing)).CancelRequested);
        var report = await worker.ReportAsync(scan.Id, TestWorker.Finding(project.Domain.Hostname, "/x"));
        Assert.Equal(HttpStatusCode.Conflict, report.StatusCode);
        Assert.Equal(ScanStatus.Cancelling, (await owner.GetScanAsync(scan.Id)).Status);
    }

    // ---------- isolation ----------

    [Fact]
    public async Task Another_organization_gets_404_on_scans()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        var scan = await owner.StartScanAsync(project.Id);
        var stranger = await factory.NewClientAsync("Other Org");

        Assert.Equal(HttpStatusCode.NotFound, (await stranger.Client.GetAsync($"/api/v1/scans/{scan.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.Client.PostAsync($"/api/v1/scans/{scan.Id}/cancel", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.Client.PostAsync($"/api/v1/websites/{project.Id}/scans", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.Client.GetAsync($"/api/v1/websites/{project.Id}/scans")).StatusCode);
        await owner.Client.PostAsync($"/api/v1/scans/{scan.Id}/cancel", null);
    }

    [Fact]
    public async Task Completing_a_scan_needs_the_list_of_tested_places()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        var scan = await owner.StartScanAsync(project.Id);
        var worker = await TestWorker.RegisterAsync(factory);
        await worker.ClaimAsync(scan.Id);
        var url = $"/internal/scans/{scan.Id}/complete";
        var place = new TestedPlace("DNC-CFG-001", project.Domain.Hostname, "/", null);

        Assert.Equal(HttpStatusCode.BadRequest, (await worker.Client.PostAsync(url, null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await worker.Client.PostJsonAsync(url, new { })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await worker.Client.PostJsonAsync(url, new CompleteScanRequest([null!]))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await worker.Client.PostJsonAsync(url, new CompleteScanRequest([place with { TestId = "" }]))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await worker.Client.PostJsonAsync(url,
            new CompleteScanRequest([.. Enumerable.Repeat(place, CompleteScanRequestValidator.MaxTested + 1)]))).StatusCode);
        Assert.Equal(ScanStatus.Running, (await owner.GetScanAsync(scan.Id)).Status);

        await worker.CompleteAsync(scan.Id); // an empty list is fine: nothing was retested
        Assert.Equal(ScanStatus.Completed, (await owner.GetScanAsync(scan.Id)).Status);
    }

    [Fact]
    public async Task Worker_keys_and_user_tokens_each_open_only_their_own_door()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        var scan = await owner.StartScanAsync(project.Id);
        var worker = await TestWorker.RegisterAsync(factory);
        var otherWorker = await TestWorker.RegisterAsync(factory);
        await worker.ClaimAsync(scan.Id);

        Assert.Equal(HttpStatusCode.Unauthorized, (await owner.Client.PostAsync("/internal/scans/claim", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await worker.Client.GetAsync("/api/v1/websites")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherWorker.Client.PostJsonAsync($"/internal/scans/{scan.Id}/complete", new CompleteScanRequest([]))).StatusCode);

        var anonymous = factory.CreateHttpsClient();
        anonymous.DefaultRequestHeaders.Add("X-Worker-Key", "dncw_made-up");
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsync("/internal/scans/claim", null)).StatusCode);
    }

    // ---------- recovery ----------

    [Fact]
    public async Task A_scan_whose_worker_went_silent_goes_back_to_the_queue()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        var scan = await owner.StartScanAsync(project.Id);
        var worker = await TestWorker.RegisterAsync(factory);
        await worker.ClaimAsync(scan.Id); // claimed, but this worker never sent a heartbeat

        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<ScanMaintenance>().RunAsync(CancellationToken.None);
        }

        Assert.Equal(ScanStatus.Queued, (await owner.GetScanAsync(scan.Id)).Status);
        await owner.Client.PostAsync($"/api/v1/scans/{scan.Id}/cancel", null);
    }

    private async Task LosePermissionAsync(SignedInUser owner, ProjectDetails project, PermissionLoss loss)
    {
        var response = loss switch
        {
            PermissionLoss.Revoked => await owner.Client.DeleteAsync($"/api/v1/websites/{project.Id}/scope"),
            PermissionLoss.Replaced => await owner.Client.PutJsonAsync($"/api/v1/websites/{project.Id}/scope",
                await owner.AuthorizationRequestAsync(project.Domain.Hostname, inScope: [project.Domain.Hostname])),
            _ => await owner.Client.PutJsonAsync($"/api/v1/websites/{project.Id}/domain", new ChangeDomainRequest(ProjectKit.NewDomain()))
        };
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    }

    private async Task RevokeBehindTheApisBackAsync(Guid projectId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var authorization = await db.ScanAuthorizations.IgnoreQueryFilters().SingleAsync(a => a.ProjectId == projectId && a.RevokedAt == null);
        authorization.Revoke(AuthorizationRevokeReason.RevokedByClient, DateTimeOffset.UtcNow);
        await db.SaveChangesAsync();
    }

    /// <summary>Other tests release methodology versions, so "latest" is read, not hard-coded.</summary>
    private async Task<string> LatestReleasedMethodologyAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.MethodologyVersions
            .Where(v => v.Status == Domain.Methodology.MethodologyStatus.Released)
            .OrderByDescending(v => v.ReleasedAt)
            .Select(v => v.Version)
            .FirstAsync();
    }
}
