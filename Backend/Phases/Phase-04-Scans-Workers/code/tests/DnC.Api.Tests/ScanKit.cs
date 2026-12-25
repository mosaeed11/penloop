using System.Net;
using System.Net.Http.Json;
using DnC.Application.Scans;
using DnC.Application.Workers;
using DnC.Domain.Findings;
using DnC.Domain.Scans;
using DnC.Infrastructure.Workers;
using Microsoft.Extensions.DependencyInjection;

namespace DnC.Api.Tests;

/// <summary>A pretend worker that talks to /internal/* with its own key, like the real one will.</summary>
public sealed class TestWorker(HttpClient client, Guid id)
{
    public HttpClient Client { get; } = client;
    public Guid Id { get; } = id;

    public static async Task<TestWorker> RegisterAsync(ApiFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<WorkerRegistry>();
        var (worker, key) = await registry.RegisterAsync($"test-worker-{Guid.NewGuid():N}", CancellationToken.None);

        var client = factory.CreateHttpsClient();
        client.DefaultRequestHeaders.Add(WorkerKeys.Header, key);
        return new TestWorker(client, worker.Id);
    }

    /// <summary>
    /// Claims until it gets the scan the test expects. The queue is shared by the whole test
    /// database, so a scan left queued by an earlier run is failed and skipped.
    /// </summary>
    public async Task<ScanJob> ClaimAsync(Guid expectedScanId)
    {
        for (var i = 0; i < 100; i++)
        {
            var response = await Client.PostAsync("/internal/scans/claim", null);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var job = await response.ReadAsync<ScanJob>();
            if (job.ScanId == expectedScanId)
            {
                return job;
            }
            await Client.PostJsonAsync($"/internal/scans/{job.ScanId}/fail", new FailScanRequest("left over from an earlier test run"));
        }
        throw new Xunit.Sdk.XunitException("The expected scan never came out of the queue.");
    }

    public async Task<ProgressResponse> ProgressAsync(Guid scanId, ScanStage stage) =>
        await (await Client.PostJsonAsync($"/internal/scans/{scanId}/progress", new ProgressRequest(stage))).ReadAsync<ProgressResponse>();

    public Task<HttpResponseMessage> ReportAsync(Guid scanId, params ReportedFinding[] findings) =>
        Client.PostJsonAsync($"/internal/scans/{scanId}/findings", new ReportFindingsRequest(findings));

    public async Task CompleteAsync(Guid scanId, params TestedPlace[] tested) =>
        Assert.Equal(HttpStatusCode.NoContent,
            (await Client.PostJsonAsync($"/internal/scans/{scanId}/complete", new CompleteScanRequest(tested))).StatusCode);

    public static TestedPlace Place(ReportedFinding finding) => new(finding.TestId, finding.Asset, finding.Endpoint, finding.Parameter);

    public static ReportedFinding Finding(string host, string endpoint, string testId = "DNC-CFG-001", Severity severity = Severity.Medium, string? parameter = null) =>
        new(testId, $"{testId} on {endpoint}", severity, host, endpoint, parameter, "GET", "What was found", "What it allows", "How to fix it", null);
}

public static class ScanKit
{
    public static async Task<ScanResponse> StartScanAsync(this SignedInUser owner, Guid projectId) =>
        await (await owner.Client.PostAsync($"/api/projects/{projectId}/scans", null)).ReadAsync<ScanResponse>();

    public static async Task<ScanResponse> GetScanAsync(this SignedInUser owner, Guid scanId) =>
        await (await owner.Client.GetAsync($"/api/scans/{scanId}")).ReadAsync<ScanResponse>();

    /// <summary>Runs a whole scan that finds exactly <paramref name="findings"/> and tests nowhere else.</summary>
    public static Task<ScanResponse> RunScanAsync(this SignedInUser owner, ApiFactory factory, Guid projectId, params ReportedFinding[] findings) =>
        owner.RunScanAsync(factory, projectId, findings, retested: []);

    /// <summary>The same, and the places of <paramref name="retested"/> were tested again with nothing found there.</summary>
    public static async Task<ScanResponse> RunScanAsync(this SignedInUser owner, ApiFactory factory, Guid projectId,
        ReportedFinding[] findings, ReportedFinding[] retested)
    {
        var scan = await owner.StartScanAsync(projectId);
        var worker = await TestWorker.RegisterAsync(factory);
        await worker.ClaimAsync(scan.Id);
        await worker.ProgressAsync(scan.Id, ScanStage.Testing);
        if (findings.Length > 0)
        {
            var report = await worker.ReportAsync(scan.Id, findings);
            Assert.Equal(HttpStatusCode.OK, report.StatusCode);
        }
        await worker.CompleteAsync(scan.Id, [.. findings.Concat(retested).Select(TestWorker.Place)]);
        return await owner.GetScanAsync(scan.Id);
    }
}
