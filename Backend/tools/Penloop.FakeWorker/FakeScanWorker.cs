using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Penloop.Api.Features.Workers;
using Penloop.Domain.Findings;
using Penloop.Domain.Scans;
using Penloop.Domain.Workers;

namespace Penloop.FakeWorker;

/// <summary>
/// Plays the worker's side of /internal/* with invented findings, to try the product end to end before
/// the real worker exists. It never sends a single request to the site being "scanned".
/// </summary>
public sealed class FakeScanWorker(HttpClient api, TimeSpan stepDelay, Action<string> log)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) }
    };

    private sealed record Sample(string TestId, string Title, Severity Severity, string Endpoint, string? Parameter);

    private static readonly Sample[] Samples =
    [
        new("DNC-CFG-001", "Missing Content-Security-Policy header", Severity.Low, "/", null),
        new("DNC-CFG-001", "Server version disclosed in headers", Severity.Info, "/about", null),
        new("DNC-TLS-001", "TLS 1.0 still accepted", Severity.Medium, "/", null),
        new("DNC-INJ-001", "SQL injection in the search box", Severity.Critical, "/search", "q"),
        new("DNC-XSS-001", "Reflected XSS in the error page", Severity.High, "/error", "message"),
        new("DNC-AUTH-001", "No limit on login attempts", Severity.Medium, "/login", null)
    ];

    // Each command is delivered once, and it can arrive in the middle of a scan: finish the scan, then stop.
    private bool _stopAsked;

    /// <summary>False once the admin panel has asked the worker to restart or shut down.</summary>
    public async Task<bool> HeartbeatAsync(Guid? currentScan, CancellationToken ct)
    {
        var answer = await PostAsync<HeartbeatResponse>("/internal/workers/heartbeat",
            new HeartbeatRequest(currentScan is null ? 0 : 1, null, null, "fake-worker", currentScan), ct);
        _stopAsked |= answer!.Commands.Any(c => c.Type != WorkerCommandType.StopScan); // a stopped scan also shows up in progress
        return !_stopAsked;
    }

    /// <summary>Claims one scan and plays it through. Null when the queue is empty.</summary>
    public async Task<Guid?> RunNextAsync(CancellationToken ct)
    {
        var job = await PostAsync<ScanJob>("/internal/scans/claim", null, ct);
        if (job is null)
        {
            return null;
        }

        log($"Scan {job.ScanId}: {job.Hostname}, {job.Tests.Count} tests, {job.Profile}");
        foreach (var stage in Enum.GetValues<ScanStage>())
        {
            var progress = await PostAsync<ProgressResponse>($"/internal/scans/{job.ScanId}/progress", new ProgressRequest(stage), ct);
            if (progress!.CancelRequested)
            {
                await PostAsync<object>($"/internal/scans/{job.ScanId}/cancelled", null, ct);
                log("  cancelled");
                return job.ScanId;
            }

            log($"  {stage}");
            if (stage == ScanStage.Testing && FindingsFor(job) is { Count: > 0 } findings)
            {
                await PostAsync<ReportFindingsResponse>($"/internal/scans/{job.ScanId}/findings", new ReportFindingsRequest(findings), ct);
                log($"  sent {findings.Count} invented findings");
            }
            await HeartbeatAsync(job.ScanId, ct);
            await Task.Delay(stepDelay, ct);
        }

        await PostAsync<object>($"/internal/scans/{job.ScanId}/complete", new CompleteScanRequest(PlacesFor(job)), ct);
        log("  completed");
        return job.ScanId;
    }

    /// <summary>
    /// Only tests the job asks for. About one in four is left out, different ones in each scan, so
    /// comparing two scans has something new and something fixed to show.
    /// </summary>
    private static List<ReportedFinding> FindingsFor(ScanJob job)
    {
        var random = new Random(BitConverter.ToInt32(job.ScanId.ToByteArray(), 12));
        return Samples
            .Where(s => job.Tests.Any(t => t.TestId == s.TestId) && random.Next(4) > 0)
            .Select(s => new ReportedFinding(
                s.TestId, $"[Simulated] {s.Title}", s.Severity, job.Hostname, s.Endpoint, s.Parameter, "GET",
                "Invented by the fake worker. Nothing was tested.", "None: this is sample data.", "None needed.",
                new ReportedEvidence($"GET {s.Endpoint} HTTP/1.1\nHost: {job.Hostname}", "HTTP/1.1 200 OK", null, "Sample evidence", null)))
            .ToList();
    }

    /// <summary>Every sample counts as tested, including the ones left out of the findings: those show as fixed.</summary>
    private static List<TestedPlace> PlacesFor(ScanJob job) =>
        Samples.Where(s => job.Tests.Any(t => t.TestId == s.TestId))
            .Select(s => new TestedPlace(s.TestId, job.Hostname, s.Endpoint, s.Parameter))
            .ToList();

    private async Task<T?> PostAsync<T>(string path, object? body, CancellationToken ct) where T : class
    {
        using var response = await api.PostAsync(path, body is null ? null : JsonContent.Create(body, body.GetType(), options: Json), ct);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"{path}: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync(ct)}");
        }
        return response.StatusCode == HttpStatusCode.NoContent ? null : await response.Content.ReadFromJsonAsync<T>(Json, ct);
    }
}
