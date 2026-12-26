using System.Net;
using System.Net.Http.Headers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Penloop.Api.Features.Account;
using Penloop.Api.Features.Auth;
using Penloop.Api.Features.ExpertReview;
using Penloop.Api.Features.Notifications;
using Penloop.Api.Features.Scans;
using Penloop.Domain.ExpertReviews;
using Penloop.Domain.Notifications;
using Penloop.Domain.Reports;
using Penloop.Domain.Scans;
using Penloop.Domain.Schedules;
using Penloop.Infrastructure.Persistence;

namespace Penloop.Api.Tests;

[Collection(ApiCollection.Name)]
public sealed class WorkflowTests(ApiFactory factory)
{
    // ---------- schedules ----------

    [Fact]
    public async Task Schedule_needs_a_verified_domain_and_only_one_per_project()
    {
        var owner = await factory.NewClientAsync();
        var unverified = await owner.NewProjectAsync();
        var refused = await owner.Client.PostJsonAsync($"/api/v1/websites/{unverified.Id}/schedule", new CreateScheduleRequest(ScheduleFrequency.Weekly, null));
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);

        var project = await owner.NewScannableProjectAsync(factory);
        var created = await (await owner.Client.PostJsonAsync($"/api/v1/websites/{project.Id}/schedule", new CreateScheduleRequest(ScheduleFrequency.Weekly, null)))
            .ReadAsync<ScheduleResponse>();
        Assert.True(created.IsActive);
        Assert.True(created.NextRunAt > DateTimeOffset.UtcNow.AddDays(6));

        Assert.Equal(HttpStatusCode.Conflict,
            (await owner.Client.PostJsonAsync($"/api/v1/websites/{project.Id}/schedule", new CreateScheduleRequest(ScheduleFrequency.Daily, null))).StatusCode);
        await owner.Client.DeleteAsync($"/api/v1/schedules/{created.Id}");
    }

    [Fact]
    public async Task Due_schedule_starts_a_scan_and_skips_with_a_reason_when_permission_is_gone()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        var schedule = await (await owner.Client.PostJsonAsync($"/api/v1/websites/{project.Id}/schedule", new CreateScheduleRequest(ScheduleFrequency.Daily, null)))
            .ReadAsync<ScheduleResponse>();

        // due now
        await owner.Client.PatchJsonAsync($"/api/v1/schedules/{schedule.Id}", new UpdateScheduleRequest(null, DateTimeOffset.UtcNow.AddDays(-1), null));
        await RunSchedulerAsync();

        var after = await (await owner.Client.GetAsync($"/api/v1/websites/{project.Id}/schedule")).ReadAsync<ScheduleResponse>();
        Assert.Equal(ScheduleRunOutcome.Started, after.LastRunOutcome);
        Assert.True(after.NextRunAt > DateTimeOffset.UtcNow);
        var scan = await owner.GetScanAsync(after.LastScanId!.Value);
        Assert.Equal(ScanTrigger.Schedule, scan.Trigger);

        // permission revoked: the next run is skipped and the managers are told why
        await owner.Client.DeleteAsync($"/api/v1/websites/{project.Id}/scope");
        await owner.Client.PatchJsonAsync($"/api/v1/schedules/{schedule.Id}", new UpdateScheduleRequest(null, DateTimeOffset.UtcNow.AddMinutes(-1), null));
        await RunSchedulerAsync();

        var skipped = await (await owner.Client.GetAsync($"/api/v1/websites/{project.Id}/schedule")).ReadAsync<ScheduleResponse>();
        Assert.Equal(ScheduleRunOutcome.Skipped, skipped.LastRunOutcome);
        var notifications = await (await owner.Client.GetAsync("/api/v1/notifications")).ReadAsync<NotificationList>();
        Assert.Contains(notifications.Page.Items, n => n.Type == NotificationType.ScheduledScanSkipped);
        await owner.Client.DeleteAsync($"/api/v1/schedules/{schedule.Id}");
    }

    [Fact]
    public async Task Paused_schedule_does_not_run()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        var schedule = await (await owner.Client.PostJsonAsync($"/api/v1/websites/{project.Id}/schedule", new CreateScheduleRequest(ScheduleFrequency.Daily, null)))
            .ReadAsync<ScheduleResponse>();
        await owner.Client.PatchJsonAsync($"/api/v1/schedules/{schedule.Id}", new UpdateScheduleRequest(null, DateTimeOffset.UtcNow.AddDays(-1), false));

        await RunSchedulerAsync();

        var after = await (await owner.Client.GetAsync($"/api/v1/websites/{project.Id}/schedule")).ReadAsync<ScheduleResponse>();
        Assert.False(after.IsActive);
        Assert.Null(after.LastRunAt);
        await owner.Client.DeleteAsync($"/api/v1/schedules/{schedule.Id}");
    }

    // ---------- notifications ----------

    [Fact]
    public async Task Finished_scan_notifies_the_organization_and_read_marks_work()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        await owner.RunScanAsync(factory, project.Id, TestWorker.Finding(project.Domain.Hostname, "/x"));

        var list = await (await owner.Client.GetAsync("/api/v1/notifications?unreadOnly=true")).ReadAsync<NotificationList>();
        var completed = Assert.Single(list.Page.Items, n => n.Type == NotificationType.ScanCompleted);
        Assert.True(list.Unread >= 1);

        Assert.Equal(HttpStatusCode.NoContent, (await owner.Client.PatchAsync($"/api/v1/notifications/{completed.Id}/read", null)).StatusCode);
        var stranger = await factory.NewClientAsync("Other Org");
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.Client.PatchAsync($"/api/v1/notifications/{completed.Id}/read", null)).StatusCode);

        await owner.Client.PostAsync("/api/v1/notifications/read-all", null);
        Assert.Equal(0, (await (await owner.Client.GetAsync("/api/v1/notifications")).ReadAsync<NotificationList>()).Unread);
    }

    // ---------- expert review, client side ----------

    [Fact]
    public async Task Expert_review_request_marks_the_scan_as_waiting_and_allows_one_at_a_time()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        var scan = await owner.RunScanAsync(factory, project.Id, TestWorker.Finding(project.Domain.Hostname, "/x"));

        var review = await (await owner.Client.PostJsonAsync($"/api/v1/scans/{scan.Id}/expert-review", new CreateExpertReviewRequest("Please check the login flow")))
            .ReadAsync<ExpertReviewResponse>();
        Assert.Equal(scan.Id, review.ScanId);
        Assert.Equal(ExpertRequestStatus.Open, review.Status);
        Assert.True((await owner.GetScanAsync(scan.Id)).WaitingForHumanReview);

        var again = await owner.Client.PostJsonAsync($"/api/v1/scans/{scan.Id}/expert-review", new CreateExpertReviewRequest(null));
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);

        var message = await (await owner.Client.PostJsonAsync($"/api/v1/expert-reviews/{review.Id}/messages", new ExpertMessageRequest("Staging login: use the test account")))
            .ReadAsync<ExpertMessageView>();
        Assert.Equal(MessageSenderRole.Client, message.SenderRole);
        Assert.Single((await (await owner.Client.GetAsync($"/api/v1/expert-reviews/{review.Id}")).ReadAsync<ExpertReviewResponse>()).Messages);

        Assert.Equal(HttpStatusCode.NoContent, (await owner.Client.PostAsync($"/api/v1/expert-reviews/{review.Id}/cancel", null)).StatusCode);
        Assert.False((await owner.GetScanAsync(scan.Id)).WaitingForHumanReview);

        var listed = await (await owner.Client.GetAsync("/api/v1/expert-reviews")).ReadAsync<List<ExpertReviewListItem>>();
        Assert.Equal((review.Id, project.Id), (Assert.Single(listed).Id, listed[0].ProjectId));
        var otherSite = await owner.NewProjectAsync();
        Assert.Empty(await (await owner.Client.GetAsync($"/api/v1/expert-reviews?websiteId={otherSite.Id}")).ReadAsync<List<ExpertReviewListItem>>());

        var stranger = await factory.NewClientAsync("Other Org");
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.Client.GetAsync($"/api/v1/expert-reviews/{review.Id}")).StatusCode);
        Assert.Empty(await (await stranger.Client.GetAsync("/api/v1/expert-reviews")).ReadAsync<List<ExpertReviewListItem>>());
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.Client.GetAsync($"/api/v1/expert-reviews?websiteId={project.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await stranger.Client.PostJsonAsync($"/api/v1/scans/{scan.Id}/expert-review", new CreateExpertReviewRequest(null))).StatusCode);
    }

    [Fact]
    public async Task Expert_review_needs_a_completed_scan()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        var queued = await (await owner.Client.PostAsync($"/api/v1/websites/{project.Id}/scans", null)).ReadAsync<ScanResponse>();
        var response = await owner.Client.PostJsonAsync($"/api/v1/scans/{queued.Id}/expert-review", new CreateExpertReviewRequest(null));
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("scan_not_completed", await response.ProblemCodeAsync());
        Assert.Equal(HttpStatusCode.NotFound,
            (await owner.Client.PostJsonAsync($"/api/v1/scans/{Guid.NewGuid()}/expert-review", new CreateExpertReviewRequest(null))).StatusCode);
    }

    // ---------- account ----------

    [Fact]
    public async Task Account_profile_can_be_read_and_renamed()
    {
        var owner = await factory.NewClientAsync("Rename Org");
        var account = await (await owner.Client.GetAsync("/api/v1/account/profile")).ReadAsync<AccountResponse>();
        Assert.Equal("Rename Org", account.OrganizationName);
        Assert.Equal("owner", account.OrganizationRole);

        var renamed = await (await owner.Client.PutJsonAsync("/api/v1/account/profile", new UpdateAccountRequest("  New Name "))).ReadAsync<AccountResponse>();
        Assert.Equal("New Name", renamed.FullName);
    }

    [Fact]
    public async Task Mfa_turns_on_only_after_a_correct_code_and_is_then_required_at_login()
    {
        var owner = await factory.NewClientAsync();
        var setup = await (await owner.Client.PostAsync("/api/v1/account/2fa/configure", null)).ReadAsync<MfaSetupResponse>();
        Assert.StartsWith("otpauth://totp/", setup.AuthenticatorUri);

        Assert.Equal(HttpStatusCode.BadRequest, (await owner.Client.PostJsonAsync("/api/v1/account/2fa/confirm", new MfaCodeRequest("000000"))).StatusCode);
        Assert.False((await (await owner.Client.GetAsync("/api/v1/account/profile")).ReadAsync<AccountResponse>()).MfaEnabled);

        var enabled = await (await owner.Client.PostJsonAsync("/api/v1/account/2fa/confirm", new MfaCodeRequest(Totp.Compute(setup.SharedKey.Replace(" ", "").ToUpperInvariant(), DateTimeOffset.UtcNow))))
            .ReadAsync<MfaEnabledResponse>();
        Assert.Equal(10, enabled.RecoveryCodes.Count);

        // new recovery codes need a code from the app, and replace the old ones
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.Client.PostJsonAsync("/api/v1/account/2fa/recovery-codes", new MfaCodeRequest("000000"))).StatusCode);
        var fresh = await (await owner.Client.PostJsonAsync("/api/v1/account/2fa/recovery-codes",
                new MfaCodeRequest(Totp.Compute(setup.SharedKey.Replace(" ", "").ToUpperInvariant(), DateTimeOffset.UtcNow.AddSeconds(30)))))
            .ReadAsync<MfaEnabledResponse>();
        Assert.Equal(10, fresh.RecoveryCodes.Count);
        Assert.Empty(fresh.RecoveryCodes.Intersect(enabled.RecoveryCodes));

        var login = await factory.CreateHttpsClient().PostJsonAsync("/api/v1/auth/login", new LoginRequest(owner.Email, owner.Password));
        var outcome = await login.ReadAsync<LoginResponse>();
        Assert.True(outcome.MfaRequired);
        Assert.Null(outcome.AccessToken);
    }

    [Fact]
    public async Task Signing_out_another_device_and_changing_the_password_cut_other_sessions()
    {
        var owner = await factory.NewClientAsync();
        var laptop = factory.CreateHttpsClient();
        await Accounts.SignInAsync(laptop, owner.Email, owner.Password);

        var sessions = await (await owner.Client.GetAsync("/api/v1/account/sessions")).ReadAsync<List<SessionView>>();
        Assert.Equal(2, sessions.Count);
        var other = Assert.Single(sessions, s => !s.IsCurrent);

        Assert.Equal(HttpStatusCode.NoContent, (await owner.Client.DeleteAsync($"/api/v1/account/sessions/{other.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await laptop.GetAsync("/api/v1/account/profile")).StatusCode);

        var phone = factory.CreateHttpsClient();
        await Accounts.SignInAsync(phone, owner.Email, owner.Password);
        Assert.Equal(HttpStatusCode.NoContent,
            (await owner.Client.PostJsonAsync("/api/v1/account/password", new ChangePasswordRequest(owner.Password, "An0ther!Passw0rd"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await phone.GetAsync("/api/v1/account/profile")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.Client.GetAsync("/api/v1/account/profile")).StatusCode);
    }

    // ---------- database rules ----------

    [Fact]
    public async Task Only_one_automated_report_per_scan_even_without_the_api()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        var scan = await owner.RunScanAsync(factory, project.Id);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Reports.Add(Report.Request(owner.OrgId!.Value, scan.Id, ReportKind.Automated, null, null, DateTimeOffset.UtcNow));
        await db.SaveChangesAsync();
        db.Reports.Add(Report.Request(owner.OrgId!.Value, scan.Id, ReportKind.Automated, null, null, DateTimeOffset.UtcNow));

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var sql = Assert.IsType<Microsoft.Data.SqlClient.SqlException>(error.InnerException);
        Assert.Contains(sql.Number, new[] { 2601, 2627 }); // duplicate key
    }

    private async Task RunSchedulerAsync()
    {
        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ScheduleRunner>().RunDueAsync(CancellationToken.None);
    }
}
