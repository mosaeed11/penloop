using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Penloop.Api.Features.Admin;
using Penloop.Api.Features.ExpertPanel;
using Penloop.Api.Features.ExpertReview;
using Penloop.Api.Features.Findings;
using Penloop.Api.Features.Reports;
using Penloop.Api.Features.Websites;
using Penloop.Domain.Findings;
using Penloop.Domain.Reports;
using Penloop.Infrastructure.Common;
using Penloop.Infrastructure.Persistence;

namespace Penloop.Api.Tests;

/// <summary>Expert review and false-positive cases found in the code review of phases 6–10.</summary>
[Collection(ApiCollection.Name)]
public sealed class ReviewFollowUpTests(ApiFactory factory)
{
    [Fact]
    public async Task A_cancelled_request_can_not_be_opened_by_the_expert()
    {
        var (owner, _, expert, reviewId, _) = await AssignedReviewAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await owner.Client.PostAsync($"/api/v1/expert-reviews/{reviewId}/cancel", null)).StatusCode);

        var open = await expert.Client.GetAsync($"/api/v1/expert/requests/{reviewId}");
        Assert.Equal("expert_request_cancelled", await open.ProblemCodeAsync());
    }

    [Fact]
    public async Task An_experts_false_positive_verdict_holds_in_later_scans()
    {
        var (owner, project, expert, reviewId, host) = await AssignedReviewAsync();
        var workspace = await (await expert.Client.GetAsync($"/api/v1/expert/requests/{reviewId}")).ReadAsync<ExpertWorkspace>();
        var row = workspace.Findings.Single(f => f.Endpoint == "/a");

        await expert.Client.PostJsonAsync($"/api/v1/expert/requests/{reviewId}/validate",
            new ValidateFindingRequest(row.Id, ValidationStatus.FalsePositive, "Header is set by the CDN, not missing"));

        var later = await owner.RunScanAsync(factory, project, TestWorker.Finding(host, "/a", severity: Severity.High));
        Assert.Equal(0, later.Summary.High);
        var listed = (await (await owner.Client.GetAsync($"/api/v1/scans/{later.Id}/findings?includeFalsePositives=true")).ReadAsync<PagedResult<FindingListItem>>()).Items;
        Assert.True(Assert.Single(listed).IsFalsePositive);
    }

    [Fact]
    public async Task Marking_through_an_older_scan_recounts_the_latest_one_too()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        var host = project.Domain.Hostname;
        var first = await owner.RunScanAsync(factory, project.Id, TestWorker.Finding(host, "/x", severity: Severity.High));
        var latest = await owner.RunScanAsync(factory, project.Id, TestWorker.Finding(host, "/x", severity: Severity.High));
        Assert.Equal(1, latest.Summary.High);

        var oldRow = (await (await owner.Client.GetAsync($"/api/v1/scans/{first.Id}/findings")).ReadAsync<PagedResult<FindingListItem>>()).Items.Single();
        await owner.Client.PatchJsonAsync($"/api/v1/findings/{oldRow.Id}", new UpdateFindingRequest(true, "Test server only"));

        Assert.Equal(0, (await owner.GetScanAsync(latest.Id)).Summary.High);
        Assert.Equal(0, (await owner.GetScanAsync(first.Id)).Summary.High);
    }

    [Fact]
    public async Task A_failed_expert_report_can_be_built_again()
    {
        var (owner, _, expert, reviewId, _) = await AssignedReviewAsync();
        var workspace = await (await expert.Client.GetAsync($"/api/v1/expert/requests/{reviewId}")).ReadAsync<ExpertWorkspace>();
        foreach (var row in workspace.Findings)
        {
            await expert.Client.PostJsonAsync($"/api/v1/expert/requests/{reviewId}/validate", new ValidateFindingRequest(row.Id, ValidationStatus.Confirmed, null));
        }
        var done = await (await expert.Client.PostJsonAsync($"/api/v1/expert/requests/{reviewId}/report",
            new CompleteReviewRequest("All findings confirmed. Fix the headers first."))).ReadAsync<ExpertReviewResponse>();

        // the build failed (disk full, crash...): the client must not be stuck with it
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var report = await db.Reports.IgnoreQueryFilters().FirstAsync(r => r.Id == done.FinalReportId);
            report.MarkFailed("simulated failure", DateTimeOffset.UtcNow);
            await db.SaveChangesAsync();
        }

        var retried = await (await owner.Client.PostAsync($"/api/v1/scans/{done.ScanId}/report/generate", null)).ReadAsync<ReportStatusResponse>();
        Assert.Equal(done.FinalReportId, retried.Id);
        Assert.Equal(ReportKind.ExpertReview, retried.Kind);
        Assert.Equal(ReportStatus.Ready, retried.Status);
    }

    [Fact]
    public async Task The_first_scan_after_a_domain_change_is_a_new_baseline()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        var oldHost = project.Domain.Hostname;
        var before = await owner.RunScanAsync(factory, project.Id, TestWorker.Finding(oldHost, "/x", severity: Severity.High));

        var newHost = ProjectKit.NewDomain();
        await (await owner.Client.PutJsonAsync($"/api/v1/websites/{project.Id}/domain", new ChangeDomainRequest(newHost))).ReadAsync<ProjectDetails>();
        await owner.VerifyAsync(factory, project.Id);
        await owner.AuthorizeAsync(project.Id, newHost);

        var clean = await owner.RunScanAsync(factory, project.Id);
        Assert.True(clean.IsBaseline);
        Assert.Equal(0, clean.Summary.High);
        Assert.Equal(0, clean.Summary.Fixed); // the old site's finding wasn't fixed either
        Assert.Empty((await FindingsAsync(owner, clean.Id)).Items);

        var second = await owner.RunScanAsync(factory, project.Id, TestWorker.Finding(newHost, "/x", severity: Severity.Low));
        Assert.False(second.IsBaseline);
        Assert.Equal(1, second.Summary.New);

        // the old site's scan still reads as it did, and its report names the site it was about
        Assert.Equal(1, (await owner.GetScanAsync(before.Id)).Summary.High);
        Assert.Equal(oldHost, Assert.Single((await FindingsAsync(owner, before.Id)).Items).Asset);
        Assert.Equal(oldHost, (await ReportDataAsync(before.Id)).Hostname);

        var compare = await owner.Client.GetAsync($"/api/v1/scans/{before.Id}/compare?with={clean.Id}");
        Assert.Equal("scans_on_different_domains", await compare.ProblemCodeAsync());
    }

    [Fact]
    public async Task Narrowing_the_scope_on_the_same_domain_keeps_the_finding_open_and_the_report_says_why()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        var host = project.Domain.Hostname;
        var onApi = TestWorker.Finding($"api.{host}", "/x", severity: Severity.High);
        var onSite = TestWorker.Finding(host, "/y", severity: Severity.Low);
        await owner.RunScanAsync(factory, project.Id, onApi, onSite);

        await owner.AuthorizeAsync(project.Id, host, inScope: [host]);
        var narrow = await owner.RunScanAsync(factory, project.Id, [onSite], retested: [onApi]);

        Assert.False(narrow.IsBaseline);
        Assert.Equal(1, narrow.Summary.High);
        var report = await ReportDataAsync(narrow.Id);
        Assert.Equal("persistent, not retested in this scan", ReportDocument.StatusLabel(report.Findings.Single(f => f.Endpoint == "/x")));
        Assert.Equal("persistent", ReportDocument.StatusLabel(report.Findings.Single(f => f.Endpoint == "/y")));
        Assert.Equal("%PDF"u8.ToArray(), ReportDocument.Render(report, DateTimeOffset.UtcNow)[..4]);
    }

    [Fact]
    public async Task An_expert_closes_a_manual_finding_and_finding_it_again_is_a_regression()
    {
        var (owner, projectId, expert, reviewId, host) = await AssignedReviewAsync();
        await expert.Client.GetAsync($"/api/v1/expert/requests/{reviewId}");
        var manual = new ManualFindingRequest("DNC-CFG-001", "Reset link reusable", Severity.Critical, "/reset", "token", "POST",
            "The same reset link works twice.", null, "Invalidate the token after first use.", null, null);
        var added = await (await expert.Client.PostJsonAsync($"/api/v1/expert/requests/{reviewId}/findings", manual)).ReadAsync<ExpertFindingView>();

        // a scan can't close what an expert found by hand, even at a place it tested: it is carried
        var carried = await owner.RunScanAsync(factory, projectId, [TestWorker.Finding(host, "/a", severity: Severity.High)],
            retested: [TestWorker.Finding(host, "/reset", "DNC-CFG-001", parameter: "token")]);
        Assert.Equal(1, carried.Summary.Critical);

        var url = $"/api/v1/expert/requests/{reviewId}/fixed";
        Assert.Equal(HttpStatusCode.BadRequest, (await expert.Client.PostJsonAsync(url, new MarkFindingFixedRequest(added.Id, ""))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.Client.PostJsonAsync(url, new MarkFindingFixedRequest(added.Id, "fixed, trust me"))).StatusCode);
        var otherExpert = await factory.NewPlatformUserAsync(PlatformRoles.Expert);
        Assert.Equal(HttpStatusCode.NotFound, (await otherExpert.Client.PostJsonAsync(url, new MarkFindingFixedRequest(added.Id, "not mine"))).StatusCode);

        // the automated one was found again by the later scan, so it is not the expert's to close from here
        var automated = (await (await expert.Client.GetAsync($"/api/v1/expert/requests/{reviewId}")).ReadAsync<ExpertWorkspace>()).Findings.Single(f => f.Endpoint == "/a");
        Assert.Equal("finding_seen_later", await (await expert.Client.PostJsonAsync(url, new MarkFindingFixedRequest(automated.Id, "looks gone"))).ProblemCodeAsync());

        Assert.Equal(HttpStatusCode.NoContent,
            (await expert.Client.PostJsonAsync(url, new MarkFindingFixedRequest(added.Id, "The link now works once; tried it twice."))).StatusCode);
        Assert.Equal("finding_already_fixed", await (await expert.Client.PostJsonAsync(url, new MarkFindingFixedRequest(added.Id, "again"))).ProblemCodeAsync());

        // the scan that had carried it is corrected too, and the next one has nothing to carry
        Assert.Equal(0, (await owner.GetScanAsync(carried.Id)).Summary.Critical);
        var next = await owner.RunScanAsync(factory, projectId, TestWorker.Finding(host, "/a", severity: Severity.High));
        Assert.Equal(0, next.Summary.Critical);
        Assert.DoesNotContain((await FindingsAsync(owner, next.Id)).Items, f => f.Endpoint == "/reset");

        using (var scope = factory.Services.CreateScope())
        {
            Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<AppDbContext>().AuditLogs
                .CountAsync(l => l.Action == "finding.marked_fixed" && l.TargetId == added.Id && l.ActorId == expert.UserId));
        }

        // it comes back
        var again = await owner.RunScanAsync(factory, projectId, TestWorker.Finding(host, "/a", severity: Severity.High),
            TestWorker.Finding(host, "/reset", "DNC-CFG-001", Severity.Critical, "token"));
        Assert.Equal(1, again.Summary.Regression);
        Assert.Equal(FindingStatus.Regression, (await FindingsAsync(owner, again.Id)).Items.Single(f => f.Endpoint == "/reset").Status);
    }

    [Fact]
    public async Task An_expert_closes_an_automated_finding_that_later_scans_can_not_reach()
    {
        var (owner, projectId, expert, reviewId, _) = await AssignedReviewAsync();
        var row = (await (await expert.Client.GetAsync($"/api/v1/expert/requests/{reviewId}")).ReadAsync<ExpertWorkspace>()).Findings.Single();

        // the page was taken down, so no scan tests it again and the finding is carried
        var carried = await owner.RunScanAsync(factory, projectId);
        Assert.Equal(1, carried.Summary.High);

        Assert.Equal(HttpStatusCode.NoContent, (await expert.Client.PostJsonAsync($"/api/v1/expert/requests/{reviewId}/fixed",
            new MarkFindingFixedRequest(row.Id, "The page was taken down; its address answers 404."))).StatusCode);

        // closed in the scan that had carried it too, and the next one has nothing to carry
        Assert.Equal(0, (await owner.GetScanAsync(carried.Id)).Summary.High);
        Assert.Equal(0, (await owner.RunScanAsync(factory, projectId)).Summary.High);
    }

    [Fact]
    public async Task A_closed_finding_that_an_expert_finds_again_by_hand_is_a_regression_too()
    {
        var (owner, projectId, expert, reviewId, host) = await AssignedReviewAsync();
        var closed = (await (await expert.Client.GetAsync($"/api/v1/expert/requests/{reviewId}")).ReadAsync<ExpertWorkspace>()).Findings.Single();
        await expert.Client.PostJsonAsync($"/api/v1/expert/requests/{reviewId}/fixed", new MarkFindingFixedRequest(closed.Id, "Header is set now."));

        var clean = await owner.RunScanAsync(factory, projectId);
        var second = await (await owner.Client.PostJsonAsync($"/api/v1/scans/{clean.Id}/expert-review", new CreateExpertReviewRequest(null)))
            .ReadAsync<ExpertReviewResponse>();
        var admin = await factory.NewPlatformUserAsync(PlatformRoles.PlatformAdmin);
        await admin.Client.PostJsonAsync($"/api/v1/admin/expert-requests/{second.Id}/assign", new AssignExpertRequest(expert.UserId));
        await expert.Client.GetAsync($"/api/v1/expert/requests/{second.Id}");

        var again = await (await expert.Client.PostJsonAsync($"/api/v1/expert/requests/{second.Id}/findings", new ManualFindingRequest(
            closed.TestId, closed.Title, Severity.High, closed.Endpoint, closed.Parameter, "GET", "Gone again on one server.", null, "Set it on every server.", null, null)))
            .ReadAsync<ExpertFindingView>();

        Assert.Equal(closed.FindingId, again.FindingId);
        Assert.Equal(FindingStatus.Regression, again.Status);
        Assert.Equal(host, again.Asset);
    }

    private static async Task<PagedResult<FindingListItem>> FindingsAsync(SignedInUser owner, Guid scanId) =>
        await (await owner.Client.GetAsync($"/api/v1/scans/{scanId}/findings")).ReadAsync<PagedResult<FindingListItem>>();

    /// <summary>What the PDF is drawn from.</summary>
    private async Task<ReportData> ReportDataAsync(Guid scanId)
    {
        using var scope = factory.Services.CreateScope();
        var report = Report.Request(Guid.NewGuid(), scanId, ReportKind.Automated, null, Guid.NewGuid(), DateTimeOffset.UtcNow);
        return await scope.ServiceProvider.GetRequiredService<ReportGenerator>().LoadAsync(report, default);
    }

    /// <summary>A completed scan with one finding on /a, under review by an expert who has it assigned.</summary>
    private async Task<(SignedInUser Owner, Guid ProjectId, SignedInUser Expert, Guid ReviewId, string Host)> AssignedReviewAsync()
    {
        var owner = await factory.NewClientAsync();
        var admin = await factory.NewPlatformUserAsync(PlatformRoles.PlatformAdmin);
        var expert = await factory.NewPlatformUserAsync(PlatformRoles.Expert);
        var project = await owner.NewScannableProjectAsync(factory);
        var host = project.Domain.Hostname;
        var scan = await owner.RunScanAsync(factory, project.Id, TestWorker.Finding(host, "/a", severity: Severity.High));

        var review = await (await owner.Client.PostJsonAsync($"/api/v1/scans/{scan.Id}/expert-review", new CreateExpertReviewRequest(null)))
            .ReadAsync<ExpertReviewResponse>();
        Assert.Equal(HttpStatusCode.OK,
            (await admin.Client.PostJsonAsync($"/api/v1/admin/expert-requests/{review.Id}/assign", new AssignExpertRequest(expert.UserId))).StatusCode);
        return (owner, project.Id, expert, review.Id, host);
    }
}
