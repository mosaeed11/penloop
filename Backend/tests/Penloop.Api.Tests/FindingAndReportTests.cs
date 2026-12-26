using System.Net;
using Penloop.Api.Features.Findings;
using Penloop.Api.Features.Reports;
using Penloop.Api.Features.Workers;
using Penloop.Domain.Findings;
using Penloop.Domain.Reports;
using Penloop.Infrastructure.Common;

namespace Penloop.Api.Tests;

[Collection(ApiCollection.Name)]
public sealed class FindingAndReportTests(ApiFactory factory)
{
    [Fact]
    public async Task A_scan_that_could_not_retest_a_finding_keeps_it_open_instead_of_calling_it_fixed()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory, Domain.Authorizations.TestProfile.Advanced);
        var host = project.Domain.Hostname;
        var sqlInjection = TestWorker.Finding(host, "/search", "DNC-INJ-001", Severity.Critical, "q");
        var missingHeader = TestWorker.Finding(host, "/", "DNC-CFG-001", Severity.Low);
        await owner.RunScanAsync(factory, project.Id, sqlInjection, missingHeader);

        // a Basic scan can't run the injection test: gone from it proves nothing, even if the worker says it looked
        await owner.AuthorizeAsync(project.Id, host, Domain.Authorizations.TestProfile.Basic);
        var basic = await owner.RunScanAsync(factory, project.Id, [], retested: [sqlInjection, missingHeader]);
        Assert.Equal(1, basic.Summary.Critical);
        Assert.Equal(0, basic.Summary.Low);

        var rows = (await (await owner.Client.GetAsync($"/api/v1/scans/{basic.Id}/findings")).ReadAsync<PagedResult<FindingListItem>>()).Items;
        var injection = Assert.Single(rows, r => r.TestId == "DNC-INJ-001");
        Assert.Equal(FindingStatus.Persistent, injection.Status);
        Assert.True(injection.NotRetested);
        var headers = Assert.Single(rows, r => r.TestId == "DNC-CFG-001");
        Assert.Equal(FindingStatus.Fixed, headers.Status);
        Assert.False(headers.NotRetested);

        // still carried by the next Basic scan, so later comparisons keep seeing it
        var again = await owner.RunScanAsync(factory, project.Id);
        Assert.Equal(1, again.Summary.Critical);
        Assert.Equal(0, again.Summary.Fixed);
    }

    [Fact]
    public async Task A_finding_the_worker_never_tested_again_stays_open()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        await owner.RunScanAsync(factory, project.Id, TestWorker.Finding(project.Domain.Hostname, "/a", severity: Severity.High));

        var second = await owner.RunScanAsync(factory, project.Id);

        Assert.Equal(1, second.Summary.High);
        Assert.Equal(0, second.Summary.Fixed);
        var row = Assert.Single((await (await owner.Client.GetAsync($"/api/v1/scans/{second.Id}/findings")).ReadAsync<PagedResult<FindingListItem>>()).Items);
        Assert.Equal(FindingStatus.Persistent, row.Status);
        Assert.True(row.NotRetested);
    }

    [Fact]
    public async Task A_tested_place_is_matched_the_way_findings_are()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        var host = project.Domain.Hostname;
        await owner.RunScanAsync(factory, project.Id, TestWorker.Finding(host, "/users/17", severity: Severity.High, parameter: "Name"));

        // same endpoint once ids are normalized; host and parameter don't depend on case
        var second = await owner.RunScanAsync(factory, project.Id, [],
            retested: [TestWorker.Finding(host.ToUpperInvariant(), "/users/42?page=2", parameter: "name")]);

        Assert.Equal(1, second.Summary.Fixed);
        Assert.Equal(0, second.Summary.High);
    }

    [Fact]
    public async Task Findings_list_puts_critical_first_and_filters()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        var host = project.Domain.Hostname;
        var scan = await owner.RunScanAsync(factory, project.Id,
            TestWorker.Finding(host, "/low", severity: Severity.Low),
            TestWorker.Finding(host, "/critical", severity: Severity.Critical),
            TestWorker.Finding(host, "/medium", severity: Severity.Medium),
            TestWorker.Finding(host, "/high", severity: Severity.High));

        var all = await (await owner.Client.GetAsync($"/api/v1/scans/{scan.Id}/findings")).ReadAsync<PagedResult<FindingListItem>>();
        Assert.Equal(["/critical", "/high", "/medium", "/low"], all.Items.Select(f => f.Endpoint));

        var filtered = await (await owner.Client.GetAsync($"/api/v1/scans/{scan.Id}/findings?severity=high&severity=critical&endpoint=CRIT"))
            .ReadAsync<PagedResult<FindingListItem>>();
        Assert.Equal("/critical", Assert.Single(filtered.Items).Endpoint);

        Assert.Equal(HttpStatusCode.BadRequest, (await owner.Client.GetAsync($"/api/v1/scans/{scan.Id}/findings?severity=huge")).StatusCode);
    }

    [Fact]
    public async Task False_positive_needs_a_reason_and_leaves_the_counts()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        var scan = await owner.RunScanAsync(factory, project.Id, TestWorker.Finding(project.Domain.Hostname, "/x", severity: Severity.High));
        Assert.Equal(1, scan.Summary.High);
        var item = (await (await owner.Client.GetAsync($"/api/v1/scans/{scan.Id}/findings")).ReadAsync<PagedResult<FindingListItem>>()).Items[0];

        Assert.Equal(HttpStatusCode.BadRequest,
            (await owner.Client.PatchJsonAsync($"/api/v1/findings/{item.Id}", new UpdateFindingRequest(true, null))).StatusCode);

        var marked = await (await owner.Client.PatchJsonAsync($"/api/v1/findings/{item.Id}", new UpdateFindingRequest(true, "Test page, not reachable in production")))
            .ReadAsync<FindingDetails>();
        Assert.True(marked.IsFalsePositive);
        Assert.Equal(0, (await owner.GetScanAsync(scan.Id)).Summary.High);

        // hidden from the list unless asked for
        Assert.Empty((await (await owner.Client.GetAsync($"/api/v1/scans/{scan.Id}/findings")).ReadAsync<PagedResult<FindingListItem>>()).Items);
        Assert.Single((await (await owner.Client.GetAsync($"/api/v1/scans/{scan.Id}/findings?includeFalsePositives=true")).ReadAsync<PagedResult<FindingListItem>>()).Items);

        await owner.Client.PatchJsonAsync($"/api/v1/findings/{item.Id}", new UpdateFindingRequest(false, null));
        Assert.Equal(1, (await owner.GetScanAsync(scan.Id)).Summary.High);
    }

    [Fact]
    public async Task History_follows_one_finding_across_scans()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        var a = TestWorker.Finding(project.Domain.Hostname, "/a");
        await owner.RunScanAsync(factory, project.Id, a);
        await owner.RunScanAsync(factory, project.Id, [], retested: [a]);
        var third = await owner.RunScanAsync(factory, project.Id, a);

        var item = (await (await owner.Client.GetAsync($"/api/v1/scans/{third.Id}/findings")).ReadAsync<PagedResult<FindingListItem>>()).Items[0];
        var history = await (await owner.Client.GetAsync($"/api/v1/findings/{item.Id}/history")).ReadAsync<FindingHistory>();

        Assert.Equal([FindingStatus.Regression, FindingStatus.Fixed, FindingStatus.New], history.Scans.Select(s => s.Status));
    }

    [Fact]
    public async Task Compare_two_chosen_scans()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        var host = project.Domain.Hostname;
        var a = TestWorker.Finding(host, "/a");
        var b = TestWorker.Finding(host, "/b");
        var c = TestWorker.Finding(host, "/c");

        var first = await owner.RunScanAsync(factory, project.Id, a, b);
        var second = await owner.RunScanAsync(factory, project.Id, [a], retested: [b]);
        var third = await owner.RunScanAsync(factory, project.Id, a, b, c);

        // it doesn't matter which of the two is in the path: the older scan is worked out from the dates
        var compare = await (await owner.Client.GetAsync($"/api/v1/scans/{third.Id}/compare?with={second.Id}"))
            .ReadAsync<CompareResponse>();

        Assert.Equal(second.Id, compare.OlderScanId);
        Assert.Equal("/a", Assert.Single(compare.Persistent).Endpoint);
        Assert.Equal("/c", Assert.Single(compare.New).Endpoint);
        Assert.Equal("/b", Assert.Single(compare.Regression).Endpoint);
        Assert.Empty(compare.Fixed);

        var reverse = await (await owner.Client.GetAsync($"/api/v1/scans/{first.Id}/compare?with={second.Id}"))
            .ReadAsync<CompareResponse>();
        Assert.Equal("/b", Assert.Single(reverse.Fixed).Endpoint);

        // without ?with= it is compared with the scan before it, and the first scan has none
        var previous = await (await owner.Client.GetAsync($"/api/v1/scans/{third.Id}/compare")).ReadAsync<CompareResponse>();
        Assert.Equal((second.Id, third.Id), (previous.OlderScanId, previous.NewerScanId));
        Assert.Equal("no_previous_scan", await (await owner.Client.GetAsync($"/api/v1/scans/{first.Id}/compare")).ProblemCodeAsync());

        var stranger = await factory.NewClientAsync("Other Org");
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.Client.GetAsync($"/api/v1/scans/{third.Id}/compare")).StatusCode);
    }

    [Fact]
    public async Task Pdf_report_is_built_and_downloaded_by_the_organization_only()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        var host = project.Domain.Hostname;
        var scan = await owner.RunScanAsync(factory, project.Id, TestWorker.Finding(host, "/login", severity: Severity.Critical) with
        {
            Evidence = new ReportedEvidence("POST /login\npassword=hunter2", "HTTP/1.1 200", null, null, null)
        });

        Assert.Equal(HttpStatusCode.NotFound, (await owner.Client.GetAsync($"/api/v1/scans/{scan.Id}/report/pdf")).StatusCode);

        var requested = await owner.Client.PostAsync($"/api/v1/scans/{scan.Id}/report/generate", null);
        Assert.Equal(HttpStatusCode.Accepted, requested.StatusCode);
        var status = await requested.ReadAsync<ReportStatusResponse>();
        Assert.Equal(ReportStatus.Ready, status.Status); // jobs run inline in tests

        var download = await owner.Client.GetAsync($"/api/v1/scans/{scan.Id}/report/pdf");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("application/pdf", download.Content.Headers.ContentType!.MediaType);
        var bytes = await download.Content.ReadAsByteArrayAsync();
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));

        var stranger = await factory.NewClientAsync("Other Org");
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.Client.GetAsync($"/api/v1/scans/{scan.Id}/report/pdf")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.Client.PostAsync($"/api/v1/scans/{scan.Id}/report/generate", null)).StatusCode);
    }

    [Fact]
    public async Task No_report_before_the_scan_completes()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        var scan = await owner.StartScanAsync(project.Id);

        Assert.Equal(HttpStatusCode.Conflict, (await owner.Client.PostAsync($"/api/v1/scans/{scan.Id}/report/generate", null)).StatusCode);
        await owner.Client.PostAsync($"/api/v1/scans/{scan.Id}/cancel", null);
    }

    [Fact]
    public async Task Another_organization_gets_404_on_findings()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        var scan = await owner.RunScanAsync(factory, project.Id, TestWorker.Finding(project.Domain.Hostname, "/x"));
        var item = (await (await owner.Client.GetAsync($"/api/v1/scans/{scan.Id}/findings")).ReadAsync<PagedResult<FindingListItem>>()).Items[0];
        var stranger = await factory.NewClientAsync("Other Org");

        Assert.Equal(HttpStatusCode.NotFound, (await stranger.Client.GetAsync($"/api/v1/scans/{scan.Id}/findings")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.Client.GetAsync($"/api/v1/findings/{item.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.Client.GetAsync($"/api/v1/findings/{item.Id}/history")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await stranger.Client.PatchJsonAsync($"/api/v1/findings/{item.Id}", new UpdateFindingRequest(true, "mine now"))).StatusCode);
    }
}
