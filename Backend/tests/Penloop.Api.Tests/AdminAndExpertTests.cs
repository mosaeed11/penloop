using System.Net;
using Penloop.Api.Features.Admin;
using Penloop.Api.Features.Auth;
using Penloop.Api.Features.ExpertPanel;
using Penloop.Api.Features.ExpertReview;
using Penloop.Api.Features.Findings;
using Penloop.Api.Features.Notifications;
using Penloop.Api.Features.Workers;
using Penloop.Domain.ExpertReviews;
using Penloop.Domain.Findings;
using Penloop.Domain.Notifications;
using Penloop.Domain.Scans;
using Penloop.Domain.Workers;
using Penloop.Infrastructure.Common;

namespace Penloop.Api.Tests;

[Collection(ApiCollection.Name)]
public sealed class AdminAndExpertTests(ApiFactory factory)
{
    [Fact]
    public async Task Admin_and_expert_panels_are_closed_to_everyone_else()
    {
        var client = await factory.NewClientAsync();
        var expert = await factory.NewPlatformUserAsync(PlatformRoles.Expert);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.Client.GetAsync("/api/v1/admin/overview")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await expert.Client.GetAsync("/api/v1/admin/workers")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.Client.GetAsync("/api/v1/expert/requests")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateHttpsClient().GetAsync("/api/v1/admin/audit")).StatusCode);
    }

    [Fact]
    public async Task Expert_review_from_request_to_final_report()
    {
        var owner = await factory.NewClientAsync();
        var admin = await factory.NewPlatformUserAsync(PlatformRoles.PlatformAdmin);
        var expert = await factory.NewPlatformUserAsync(PlatformRoles.Expert);
        var otherExpert = await factory.NewPlatformUserAsync(PlatformRoles.Expert);

        var project = await owner.NewScannableProjectAsync(factory);
        var host = project.Domain.Hostname;
        var loginFinding = TestWorker.Finding(host, "/login", severity: Severity.High);
        var aboutFinding = TestWorker.Finding(host, "/about", severity: Severity.Low);
        var scan = await owner.RunScanAsync(factory, project.Id, loginFinding, aboutFinding);

        // the client dismisses one finding as a false positive before asking for the review
        var list = await (await owner.Client.GetAsync($"/api/v1/scans/{scan.Id}/findings")).ReadAsync<PagedResult<FindingListItem>>();
        var about = list.Items.Single(f => f.Title.Contains("/about"));
        await owner.Client.PatchJsonAsync($"/api/v1/findings/{about.Id}", new UpdateFindingRequest(true, "It's a static page"));

        var review = await (await owner.Client.PostJsonAsync($"/api/v1/scans/{scan.Id}/expert-review", new CreateExpertReviewRequest(null)))
            .ReadAsync<ExpertReviewResponse>();

        // admin assigns it
        var queue = await (await admin.Client.GetAsync("/api/v1/admin/expert-requests?status=open")).ReadAsync<PagedResult<AdminExpertRequestItem>>();
        Assert.Contains(queue.Items, r => r.Id == review.Id);
        var assigned = await (await admin.Client.PostJsonAsync($"/api/v1/admin/expert-requests/{review.Id}/assign", new AssignExpertRequest(expert.UserId)))
            .ReadAsync<ExpertReviewResponse>();
        Assert.Equal(ExpertRequestStatus.Assigned, assigned.Status);
        var bell = await (await expert.Client.GetAsync("/api/v1/notifications")).ReadAsync<NotificationList>();
        Assert.Contains(bell.Page.Items, n => n.Type == NotificationType.ExpertAssigned);

        // only the assigned expert can see it
        Assert.Single(await (await expert.Client.GetAsync("/api/v1/expert/requests")).ReadAsync<List<ExpertRequestItem>>());
        Assert.Equal(HttpStatusCode.NotFound, (await otherExpert.Client.GetAsync($"/api/v1/expert/requests/{review.Id}")).StatusCode);

        var workspace = await (await expert.Client.GetAsync($"/api/v1/expert/requests/{review.Id}")).ReadAsync<ExpertWorkspace>();
        Assert.Equal(ExpertRequestStatus.InReview, workspace.Request.Status);
        Assert.Contains(host, workspace.AssessmentPackageJson);
        Assert.Equal(2, workspace.Findings.Count);

        var early = await expert.Client.PostJsonAsync($"/api/v1/expert/requests/{review.Id}/report", new CompleteReviewRequest("Summary written too early, before validating."));
        Assert.Equal("findings_not_validated", await early.ProblemCodeAsync());

        var login = workspace.Findings.Single(f => f.Endpoint == "/login");
        var aboutRow = workspace.Findings.Single(f => f.Endpoint == "/about");
        Assert.True(aboutRow.MarkedFalsePositiveByClient);

        // a finding id that isn't on this request's scan
        var stranger = await expert.Client.PostJsonAsync($"/api/v1/expert/requests/{review.Id}/validate", new ValidateFindingRequest(Guid.NewGuid(), ValidationStatus.Confirmed, null));
        Assert.Equal(HttpStatusCode.NotFound, stranger.StatusCode);

        var confirmed = await (await expert.Client.PostJsonAsync($"/api/v1/expert/requests/{review.Id}/validate", new ValidateFindingRequest(login.Id, ValidationStatus.Confirmed, null)))
            .ReadAsync<ExpertFindingView>();
        Assert.Equal(ValidationStatus.Confirmed, confirmed.Validation);

        // the expert says the dismissed one is real: it comes back as reopened
        var reopened = await (await expert.Client.PostJsonAsync($"/api/v1/expert/requests/{review.Id}/validate", new ValidateFindingRequest(aboutRow.Id, ValidationStatus.Confirmed, "Leaks the server version")))
            .ReadAsync<ExpertFindingView>();
        Assert.Equal(FindingStatus.Reopened, reopened.Status);
        Assert.False(reopened.MarkedFalsePositiveByClient);

        var manual = await (await expert.Client.PostJsonAsync($"/api/v1/expert/requests/{review.Id}/findings", new ManualFindingRequest(
                "DNC-AUTH-001", "Password reset token reusable", Severity.Critical, "/reset", "token", "POST",
                "The same reset link works twice.", "Account takeover.", "Invalidate the token after first use.", null, null)))
            .ReadAsync<ExpertFindingView>();
        Assert.Equal(FindingSource.Manual, manual.Source);
        Assert.Equal(ValidationStatus.Confirmed, manual.Validation);

        var withManual = await owner.GetScanAsync(scan.Id);
        Assert.Equal(1, withManual.Summary.Critical);
        Assert.Equal(1, withManual.Summary.Low); // the reopened one counts again

        await expert.Client.PostJsonAsync($"/api/v1/expert/requests/{review.Id}/messages", new ExpertMessageRequest("Starting the final write-up now."));

        var done = await (await expert.Client.PostJsonAsync($"/api/v1/expert/requests/{review.Id}/report",
                new CompleteReviewRequest("Three confirmed issues, one critical in password reset. Fix that first.")))
            .ReadAsync<ExpertReviewResponse>();
        Assert.Equal(ExpertRequestStatus.Completed, done.Status);
        Assert.NotNull(done.FinalReportId);

        // the client gets the expert's report and a notification
        var pdf = await owner.Client.GetAsync($"/api/v1/scans/{scan.Id}/report/pdf");
        Assert.Equal(HttpStatusCode.OK, pdf.StatusCode);
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType?.MediaType);
        var ownerBell = await (await owner.Client.GetAsync("/api/v1/notifications")).ReadAsync<NotificationList>();
        Assert.Contains(ownerBell.Page.Items, n => n.Type == NotificationType.ExpertReviewCompleted);
        Assert.Contains(ownerBell.Page.Items, n => n.Type == NotificationType.ExpertMessage);
        Assert.False((await owner.GetScanAsync(scan.Id)).WaitingForHumanReview);

        var audit = await (await admin.Client.GetAsync($"/api/v1/admin/audit?targetId={review.Id}")).ReadAsync<PagedResult<AuditLogView>>();
        Assert.Contains(audit.Items, a => a.Action == "expert_request.opened");
        Assert.Contains(audit.Items, a => a.Action == "expert_request.completed");

        // the next automated scan can't find what the expert found by hand: it stays open, not "fixed"
        var next = await owner.RunScanAsync(factory, project.Id, [],
            retested: [loginFinding, aboutFinding, TestWorker.Finding(host, "/reset", "DNC-AUTH-001", parameter: "token")]);
        Assert.Equal(1, next.Summary.Critical);
        Assert.Equal(0, next.Summary.High);
        var carried = (await (await owner.Client.GetAsync($"/api/v1/scans/{next.Id}/findings")).ReadAsync<PagedResult<FindingListItem>>()).Items
            .Single(f => f.Source == FindingSource.Manual);
        Assert.True(carried.NotRetested);
        Assert.Equal(ValidationStatus.Confirmed, carried.ValidationStatus);
    }

    [Fact]
    public async Task Admin_registers_rotates_and_disables_a_worker()
    {
        var admin = await factory.NewPlatformUserAsync(PlatformRoles.PlatformAdmin);
        var created = await (await admin.Client.PostJsonAsync("/api/v1/admin/workers", new RegisterWorkerRequest($"scanner-{Guid.NewGuid():N}"[..20]))).ReadAsync<WorkerKeyResponse>();
        Assert.StartsWith("dncw_", created.ApiKey);

        var oldKey = WorkerClient(created.ApiKey);
        Assert.Equal(HttpStatusCode.OK, (await Heartbeat(oldKey)).StatusCode);
        var listed = await (await admin.Client.GetAsync("/api/v1/admin/workers")).ReadAsync<List<WorkerView>>();
        Assert.Equal(WorkerState.Online, listed.Single(w => w.Id == created.WorkerId).State);

        var rotated = await (await admin.Client.PostAsync($"/api/v1/admin/workers/{created.WorkerId}/rotate-key", null)).ReadAsync<WorkerKeyResponse>();
        Assert.Equal(HttpStatusCode.Unauthorized, (await Heartbeat(oldKey)).StatusCode);
        var newKey = WorkerClient(rotated.ApiKey);
        Assert.Equal(HttpStatusCode.OK, (await Heartbeat(newKey)).StatusCode);

        var restart = await admin.Client.PostJsonAsync($"/api/v1/admin/workers/{created.WorkerId}/actions", new WorkerActionRequest(WorkerAction.RestartWorker, "update"));
        Assert.Equal(HttpStatusCode.OK, restart.StatusCode);
        var commands = await (await Heartbeat(newKey)).ReadAsync<HeartbeatResponse>();
        Assert.Contains(commands.Commands, c => c.Type == WorkerCommandType.RestartWorker);

        var idle = await admin.Client.PostJsonAsync($"/api/v1/admin/workers/{created.WorkerId}/actions", new WorkerActionRequest(WorkerAction.StopScan, null));
        Assert.Equal("worker_idle", await idle.ProblemCodeAsync());

        var disabled = await (await admin.Client.PostJsonAsync($"/api/v1/admin/workers/{created.WorkerId}/actions", new WorkerActionRequest(WorkerAction.DisableWorker, "retired")))
            .ReadAsync<WorkerView>();
        Assert.Equal(WorkerState.Disabled, disabled.State);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Heartbeat(newKey)).StatusCode);

        var audit = await (await admin.Client.GetAsync($"/api/v1/admin/audit?targetId={created.WorkerId}")).ReadAsync<PagedResult<AuditLogView>>();
        Assert.Equal(["worker.disabled", "worker.restart", "worker.key_rotated", "worker.registered"], audit.Items.Select(a => a.Action).ToArray());
    }

    [Fact]
    public async Task Admin_stopping_a_running_scan_reaches_the_worker()
    {
        var owner = await factory.NewClientAsync();
        var admin = await factory.NewPlatformUserAsync(PlatformRoles.PlatformAdmin);
        var project = await owner.NewScannableProjectAsync(factory);
        var scan = await owner.StartScanAsync(project.Id);
        var worker = await TestWorker.RegisterAsync(factory);
        await worker.ClaimAsync(scan.Id);

        var running = await (await admin.Client.GetAsync($"/api/v1/admin/scans?workerId={worker.Id}")).ReadAsync<PagedResult<AdminScanItem>>();
        Assert.Equal(scan.Id, Assert.Single(running.Items).Id);

        await admin.Client.PostJsonAsync($"/api/v1/admin/workers/{worker.Id}/actions", new WorkerActionRequest(WorkerAction.StopScan, "abuse report"));
        Assert.True((await worker.ProgressAsync(scan.Id, ScanStage.Testing)).CancelRequested);
        await worker.Client.PostAsync($"/internal/scans/{scan.Id}/cancelled", null);
        Assert.Equal(ScanStatus.Cancelled, (await owner.GetScanAsync(scan.Id)).Status);
    }

    [Fact]
    public async Task Suspended_user_is_signed_out_and_cannot_sign_in_until_restored()
    {
        var admin = await factory.NewPlatformUserAsync(PlatformRoles.PlatformAdmin);
        var user = await factory.NewClientAsync();

        var suspended = await (await admin.Client.PatchJsonAsync($"/api/v1/admin/users/{user.UserId}", new UpdateUserRequest(null, true, "chargeback")))
            .ReadAsync<AdminUserItem>();
        Assert.True(suspended.Suspended);
        Assert.Equal(HttpStatusCode.Unauthorized, (await user.Client.GetAsync("/api/v1/account/profile")).StatusCode);

        var login = await factory.CreateHttpsClient().PostJsonAsync("/api/v1/auth/login", new LoginRequest(user.Email, user.Password));
        Assert.Equal(HttpStatusCode.Forbidden, login.StatusCode);
        Assert.Equal("account_suspended", await login.ProblemCodeAsync());

        await admin.Client.PatchJsonAsync($"/api/v1/admin/users/{user.UserId}", new UpdateUserRequest(null, false, null));
        var again = await factory.CreateHttpsClient().PostJsonAsync("/api/v1/auth/login", new LoginRequest(user.Email, user.Password));
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);

        var self = await admin.Client.PatchJsonAsync($"/api/v1/admin/users/{admin.UserId}", new UpdateUserRequest(null, true, null));
        Assert.Equal("cannot_suspend_self", await self.ProblemCodeAsync());
    }

    [Fact]
    public async Task Granting_the_expert_role_shows_up_after_the_next_sign_in()
    {
        var admin = await factory.NewPlatformUserAsync(PlatformRoles.PlatformAdmin);
        var user = await factory.NewClientAsync();
        var updated = await (await admin.Client.PatchJsonAsync($"/api/v1/admin/users/{user.UserId}", new UpdateUserRequest([PlatformRoles.Expert], null, null)))
            .ReadAsync<AdminUserItem>();
        Assert.Equal([PlatformRoles.Expert], updated.Roles);

        await Accounts.SignInAsync(user.Client, user.Email, user.Password);
        Assert.Equal(HttpStatusCode.OK, (await user.Client.GetAsync("/api/v1/expert/requests")).StatusCode);

        var unknown = await admin.Client.PatchJsonAsync($"/api/v1/admin/users/{user.UserId}", new UpdateUserRequest(["Owner"], null, null));
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
    }

    [Fact]
    public async Task Methodology_draft_is_editable_until_released()
    {
        var admin = await factory.NewPlatformUserAsync(PlatformRoles.PlatformAdmin);
        var versions = await (await admin.Client.GetAsync("/api/v1/admin/methodology")).ReadAsync<List<MethodologyVersionItem>>();
        var current = versions.First(v => v.Status == Domain.Methodology.MethodologyStatus.Released);
        foreach (var leftover in versions.Where(v => v.Status == Domain.Methodology.MethodologyStatus.Draft))
        {
            // a draft left by an earlier, interrupted run
            Assert.Equal(HttpStatusCode.NoContent, (await admin.Client.DeleteAsync($"/api/v1/admin/methodology/{leftover.Id}")).StatusCode);
        }

        var name = $"t-{Guid.NewGuid():N}"[..12];
        var draft = await (await admin.Client.PostJsonAsync("/api/v1/admin/methodology", new CreateMethodologyVersionRequest(name, "Adds a header check", current.Id)))
            .ReadAsync<MethodologyVersionDetails>();
        Assert.Equal(current.Tests, draft.Tests.Count);

        var code = $"DNC-T-{Guid.NewGuid():N}"[..14].ToUpperInvariant();
        var added = await (await admin.Client.PostJsonAsync($"/api/v1/admin/methodology/{draft.Id}/tests",
                new MethodologyTestRequest(code.ToLowerInvariant(), "Security headers", "Configuration", "A02", null, "Response headers", false)))
            .ReadAsync<MethodologyTestView>();
        Assert.Equal(code, added.TestId);

        var duplicate = await admin.Client.PostJsonAsync($"/api/v1/admin/methodology/{draft.Id}/tests",
            new MethodologyTestRequest(code, "Again", "Configuration", null, null, null, false));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        var released = await (await admin.Client.PostAsync($"/api/v1/admin/methodology/{draft.Id}/release", null)).ReadAsync<MethodologyVersionDetails>();
        Assert.Equal(Domain.Methodology.MethodologyStatus.Released, released.Status);

        Assert.Equal("methodology_released", await (await admin.Client.DeleteAsync($"/api/v1/admin/methodology/{draft.Id}")).ProblemCodeAsync());
        var frozen = await admin.Client.PatchJsonAsync($"/api/v1/admin/methodology/tests/{added.Id}",
            new MethodologyTestRequest(code, "Renamed", "Configuration", null, null, null, false));
        Assert.Equal("methodology_released", await frozen.ProblemCodeAsync());

        var overview = await (await admin.Client.GetAsync("/api/v1/admin/overview")).ReadAsync<AdminOverview>();
        Assert.Equal(name, overview.ReleasedMethodology);
    }

    private HttpClient WorkerClient(string key)
    {
        var client = factory.CreateHttpsClient();
        client.DefaultRequestHeaders.Add(WorkerKeys.Header, key);
        return client;
    }

    private static Task<HttpResponseMessage> Heartbeat(HttpClient worker) =>
        worker.PostJsonAsync("/internal/workers/heartbeat", new HeartbeatRequest(0, 5, 256, "test", null));
}
