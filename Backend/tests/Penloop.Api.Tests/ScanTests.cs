using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Penloop.Domain.Enums;
using Penloop.Infrastructure.Services;

namespace Penloop.Api.Tests;

[Collection("api")]
public class ScanTests(ApiFactory api)
{
    private static Dictionary<string, string> States(JsonElement findings) => findings.EnumerateArray()
        .ToDictionary(f => f.GetProperty("title").GetString()!, f => f.GetProperty("lifecycleState").GetString()!);

    [Fact]
    public async Task A_scan_finds_real_problems_and_hides_secrets()
    {
        var domain = TestClient.NewDomain();
        api.Web.Sites[domain] = request => (request.RequestUri!.Scheme, request.RequestUri.AbsolutePath) switch
        {
            ("http", _) => FakeWeb.Html("plain"),
            (_, "/") => FakeWeb.Html("<a href='/shop'>shop</a> <a href='/billing/cards'>x</a> <a href='/logout'>x</a> <a href='https://other.example.org/'>x</a>",
            [
                ("Set-Cookie", "sid=very-secret-value; Path=/"),
                ("Server", "nginx/1.18.0"),
                .. request.Headers.TryGetValues("Origin", out var origin)
                    ? new[] { ("Access-Control-Allow-Origin", origin.First()), ("Access-Control-Allow-Credentials", "true") }
                    : []
            ]),
            (_, "/shop") => FakeWeb.Html("shop"),
            (_, "/.git/HEAD") => new HttpResponseMessage { Content = new StringContent("ref: refs/heads/main\n") },
            (_, "/.env") => new HttpResponseMessage { Content = new StringContent("APP_ENV=production\nDB_PASSWORD=hunter2\n") },
            _ => new HttpResponseMessage(HttpStatusCode.NotFound)
        };

        var owner = await TestClient.OwnerAsync(api);
        var scan = await owner.ScanAsync(await owner.ReadyWebsiteAsync(domain, excluded: ["/billing/*"], level: "standard"));
        var findings = await owner.GetAsync($"scans/{scan}/findings");
        var titles = States(findings);

        Assert.All(titles.Values, state => Assert.Equal("new", state));
        Assert.Equal("The .env file is public", findings[0].GetProperty("title").GetString()); // critical comes first
        Assert.Contains("The Git folder is public", titles.Keys);
        Assert.Contains("Any website can read signed-in responses (CORS)", titles.Keys);
        Assert.Contains("The site answers over plain HTTP", titles.Keys);
        Assert.Contains("Missing Strict-Transport-Security header", titles.Keys);
        Assert.Contains("Cookie \"sid\" is missing the Secure attribute", titles.Keys);
        Assert.Contains("The Server header shows a software version", titles.Keys);

        var json = Encoding.UTF8.GetString(await (await owner.RawAsync(HttpMethod.Get, $"scans/{scan}/report/json")).Content.ReadAsByteArrayAsync());
        Assert.Contains("DB_PASSWORD=[hidden]", json);
        Assert.DoesNotContain("hunter2", json);
        Assert.DoesNotContain("very-secret-value", json);

        var visited = api.Web.PathsOf(domain).ToList();
        Assert.Contains("/shop", visited);
        Assert.DoesNotContain("/billing/cards", visited);
        Assert.DoesNotContain("/logout", visited);
        Assert.Empty(api.Web.PathsOf("other.example.org"));
    }

    [Fact]
    public async Task A_lighter_scan_does_not_call_a_problem_fixed_without_looking()
    {
        var domain = TestClient.NewDomain();
        var isFixed = false;
        api.Web.Sites[domain] = request => (request.RequestUri!.Scheme, request.RequestUri.AbsolutePath) switch
        {
            ("https", "/") => FakeWeb.Html(string.Concat(Enumerable.Range(1, 14).Select(i => $"<a href='/p{i}'>x</a>")),
            [
                .. FakeWeb.SafeHeaders,
                .. !isFixed && request.Headers.TryGetValues("Origin", out var origin)
                    ? new[] { ("Access-Control-Allow-Origin", origin.First()), ("Access-Control-Allow-Credentials", "true") }
                    : []
            ]),
            ("https", "/p14") when !isFixed => FakeWeb.Html("last page", [("Set-Cookie", "sid=1; HttpOnly; SameSite=Lax")]),
            ("https", "/.git/HEAD") when !isFixed => new HttpResponseMessage { Content = new StringContent("ref: refs/heads/main\n") },
            ("https", "/.env") when !isFixed => new HttpResponseMessage { Content = new StringContent("DB_PASSWORD=hunter2\n") },
            ("https", ['/', 'p', ..]) => FakeWeb.Html("page"),
            _ => FakeWeb.Safe(request)
        };

        var owner = await TestClient.OwnerAsync(api);
        var website = await owner.ReadyWebsiteAsync(domain, level: "standard");
        async Task<Dictionary<string, string>> ScanAsync(string level)
        {
            await owner.SendAsync(HttpMethod.Put, $"websites/{website}/scope", TestClient.Scope(level: level));
            return States(await owner.GetAsync($"scans/{await owner.ScanAsync(website)}/findings"));
        }

        Assert.Equal(4, (await ScanAsync("standard")).Count);

        // Passive doesn't ask for these files or check CORS, and it reads fewer pages: it can't know what was fixed.
        Assert.All(await ScanAsync("passive"), f => Assert.Equal("still_open", f.Value));

        isFixed = true;
        var after = await ScanAsync("standard");
        Assert.Equal(4, after.Count);
        Assert.All(after, f => Assert.Equal("verified_clean", f.Value));
    }

    [Theory]
    [InlineData("aggressive", true)]
    [InlineData("standard", false)]
    public async Task Parameters_are_tried_only_when_the_client_chose_it(string level, bool tried)
    {
        const string sql = "SQL injection in the \"id\" parameter";
        const string xss = "Cross-site scripting (XSS) in the \"q\" parameter";
        var domain = TestClient.NewDomain();
        var isFixed = false;
        var queries = new List<string>();
        api.Web.Sites[domain] = request =>
        {
            var url = request.RequestUri!;
            if (url.Query.Length > 0)
            {
                queries.Add(Uri.UnescapeDataString(url.PathAndQuery));
            }
            var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(url.Query);
            return (url.Scheme, url.AbsolutePath) switch
            {
                ("https", "/") => FakeWeb.Html("""
                    <a href="/item?id=5&amp;lang=en">item</a> <a href="/cart?add=7">add</a> <a href="/billing?id=1">x</a> <a href="/news?delete=1">x</a>
                    <form action="/search"><input name="q" value="shoes"><button>Go</button></form>
                    <form action="/profile" method="post"><input name="name"></form>
                    <form action="/enter"><input name="user"><input type="password" name="pass"></form>
                    """, FakeWeb.SafeHeaders),
                (_, "/item") when !isFixed && query.GetValueOrDefault("id").ToString().Contains('\'') => new HttpResponseMessage(HttpStatusCode.InternalServerError)
                {
                    Content = new StringContent("You have an error in your SQL syntax near 'secret_table'")
                },
                (_, "/item") => FakeWeb.Html("item"),
                (_, "/search") => FakeWeb.Html("Results for " + (isFixed ? WebUtility.HtmlEncode(query.GetValueOrDefault("q")) : query.GetValueOrDefault("q"))),
                _ => FakeWeb.Safe(request)
            };
        };

        var owner = await TestClient.OwnerAsync(api);
        var website = await owner.ReadyWebsiteAsync(domain, excluded: ["/billing/*"], level: level);
        var found = await owner.GetAsync($"scans/{await owner.ScanAsync(website)}/findings");
        if (!tried)
        {
            Assert.Empty(found.EnumerateArray());
            Assert.Empty(queries);
            return;
        }

        Assert.Equal([sql, xss], found.EnumerateArray().Select(f => f.GetProperty("title").GetString()));
        Assert.Equal($"https://{domain}/item?id", found[0].GetProperty("affectedAsset").GetString());
        Assert.DoesNotContain("secret_table", (await owner.GetAsync($"findings/{found[0].GetProperty("id").GetGuid()}")).ToString());
        Assert.All(queries, q => Assert.True(q.StartsWith("/item?") || q.StartsWith("/search?"), q));

        isFixed = true;
        Assert.All(States(await owner.GetAsync($"scans/{await owner.ScanAsync(website)}/findings")).Values, state => Assert.Equal("verified_clean", state));
    }

    [Fact]
    public async Task A_problem_is_fixed_comes_back_and_the_comparison_shows_it()
    {
        const string hsts = "Missing Strict-Transport-Security header";
        var domain = TestClient.NewDomain();
        var fixedNow = false;
        api.Web.Sites[domain] = request => request.RequestUri!.AbsolutePath == "/" && request.RequestUri.Scheme == "https"
            ? FakeWeb.Html("home", fixedNow ? FakeWeb.SafeHeaders : FakeWeb.SafeHeaders.Skip(1).ToArray())
            : FakeWeb.Safe(request);

        var owner = await TestClient.OwnerAsync(api, "basic");
        var website = await owner.ReadyWebsiteAsync(domain);
        var first = await owner.ScanAsync(website);
        var finding = (await owner.GetAsync($"scans/{first}/findings"))[0].GetProperty("id").GetGuid();

        // the client fixes it and asks for a re-test
        fixedNow = true;
        var retest = await owner.SendAsync(HttpMethod.Post, $"findings/{finding}/retest", expected: HttpStatusCode.Accepted);
        await owner.RefusedAsync(HttpStatusCode.Forbidden, HttpMethod.Post, $"findings/{finding}/retest"); // Basic: one per cycle
        await api.RunScansAsync();
        var second = retest.GetProperty("scanId").GetGuid();
        Assert.Equal("verified_clean", States(await owner.GetAsync($"scans/{second}/findings"))[hsts]);

        fixedNow = false;
        var third = await owner.ScanAsync(website);
        Assert.Equal("regression", States(await owner.GetAsync($"scans/{third}/findings"))[hsts]);
        Assert.Equal("regression", Assert.Single(States(await owner.GetAsync($"scans/{third}/findings?state=regression"))).Value);
        await owner.RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Get, $"scans/{third}/findings?state=7");

        var withSecond = await owner.GetAsync($"scans/{third}/compare");
        Assert.Equal(2, withSecond.GetProperty("baseline").GetProperty("cycleNumber").GetInt32());
        Assert.Single(withSecond.GetProperty("regression").EnumerateArray());
        var withFirst = await owner.GetAsync($"scans/{third}/compare?with={first}");
        Assert.Single(withFirst.GetProperty("stillOpen").EnumerateArray());
        Assert.Single((await owner.GetAsync($"scans/{second}/compare")).GetProperty("verifiedClean").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, (await owner.GetAsync($"scans/{first}/compare")).GetProperty("baseline").ValueKind);

        var latest = (await owner.GetAsync($"scans/{third}/findings"))[0].GetProperty("id").GetGuid();
        var details = await owner.GetAsync($"findings/{latest}");
        Assert.Equal(1, details.GetProperty("firstSeenCycle").GetInt32());
        Assert.Equal(["regression", "verified_clean", "new"], details.GetProperty("history").EnumerateArray().Select(h => h.GetProperty("lifecycleState").GetString()));

        var history = (await owner.GetAsync($"websites/{website}/scans")).EnumerateArray().Select(s => s.GetProperty("cycleNumber").GetInt32());
        Assert.Equal([3, 2, 1], history);
        var listed = (await owner.GetAsync("websites"))[0];
        Assert.Equal(1, listed.GetProperty("openFindings").GetProperty("medium").GetInt32());
        Assert.Equal(3, listed.GetProperty("lastScan").GetProperty("cycleNumber").GetInt32());
    }

    [Fact]
    public async Task One_scan_at_a_time_even_with_many_clicks()
    {
        var domain = TestClient.NewDomain();
        api.Web.Sites[domain] = FakeWeb.Safe;
        var owner = await TestClient.OwnerAsync(api);
        var website = await owner.ReadyWebsiteAsync(domain);

        var answers = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => owner.RawAsync(HttpMethod.Post, $"websites/{website}/scans", new { cadence = "one_time" })));
        Assert.Single(answers, a => a.StatusCode == HttpStatusCode.Created);
        foreach (var refused in answers.Where(a => a.StatusCode != HttpStatusCode.Created))
        {
            Assert.Contains("already running", await refused.Content.ReadAsStringAsync());
        }

        var scan = (await owner.GetAsync($"websites/{website}/scans"))[0].GetProperty("id").GetGuid();
        await owner.RefusedAsync(HttpStatusCode.Conflict, HttpMethod.Get, $"scans/{scan}/report");
        await owner.SendAsync(HttpMethod.Post, $"scans/{scan}/cancel");
        await owner.RefusedAsync(HttpStatusCode.Conflict, HttpMethod.Post, $"scans/{scan}/cancel");
        await owner.ScanAsync(website);
    }

    [Fact]
    public async Task Scans_of_different_websites_run_at_the_same_time()
    {
        await api.RunScansAsync(); // nothing left from other tests
        using var allStarted = new ManualResetEventSlim();
        HttpResponseMessage Slow(HttpRequestMessage request)
        {
            allStarted.Wait(TimeSpan.FromSeconds(3));
            return request.RequestUri is { Scheme: "https", AbsolutePath: "/" }
                ? FakeWeb.Html(string.Concat(Enumerable.Range(1, 8).Select(i => $"<a href='/p{i}'>x</a>")), FakeWeb.SafeHeaders)
                : FakeWeb.Safe(request);
        }

        var owner = await TestClient.OwnerAsync(api, "advanced");
        async Task WaitForAsync(Guid scan, string expected)
        {
            var status = "";
            for (var i = 0; i < 100 && status != expected; i++)
            {
                await Task.Delay(200);
                status = (await owner.GetAsync($"scans/{scan}")).GetProperty("status").GetString();
            }
            Assert.Equal(expected, status);
        }

        using var worker = ActivatorUtilities.CreateInstance<ScanEngineWorker>(api.Services, Options.Create(new ScanWorkerOptions { MaxParallelScans = 3 }));
        await worker.StartAsync(CancellationToken.None);

        // one client starts the second and the third scan while the ones before are still running
        var scans = new List<Guid>();
        for (var i = 0; i < 3; i++)
        {
            var domain = TestClient.NewDomain();
            api.Web.Sites[domain] = Slow;
            scans.Add(await owner.StartAsync(await owner.ReadyWebsiteAsync(domain)));
            await WaitForAsync(scans[i], "running");
        }
        Assert.Equal(3, await api.DbAsync(db => db.SecurityScans.CountAsync(s => scans.Contains(s.Id) && s.Status == ScanStatus.Running)));

        allStarted.Set();
        foreach (var scan in scans)
        {
            await WaitForAsync(scan, "completed");
        }
        await worker.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task The_same_domain_waits_for_its_turn()
    {
        await api.RunScansAsync();
        Task<bool> RunNextAsync() => Task.Run(() => api.InScopeAsync(services => services.GetRequiredService<ScanProcessor>().RunNextAsync(CancellationToken.None)));

        var domain = TestClient.NewDomain();
        var inside = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var gate = new ManualResetEventSlim();
        api.Web.Sites[domain] = request =>
        {
            inside.TrySetResult();
            gate.Wait(TimeSpan.FromSeconds(10));
            return FakeWeb.Safe(request);
        };
        var first = await TestClient.OwnerAsync(api);
        var second = await TestClient.OwnerAsync(api);
        await first.StartAsync(await first.ReadyWebsiteAsync(domain));
        await second.StartAsync(await second.ReadyWebsiteAsync(domain));

        var running = RunNextAsync();
        await inside.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var startedToo = await RunNextAsync();
        gate.Set();
        Assert.True(await running);
        Assert.False(startedToo);

        Assert.True(await RunNextAsync());
        Assert.False(await RunNextAsync());
    }

    [Fact]
    public async Task Cancelling_or_changing_the_scope_stops_a_running_scan()
    {
        var domain = TestClient.NewDomain();
        var owner = await TestClient.OwnerAsync(api);
        var website = await owner.ReadyWebsiteAsync(domain);
        var requests = 0;
        api.Web.Sites[domain] = request =>
        {
            if (++requests == 1)
            {
                owner.SendAsync(HttpMethod.Put, $"websites/{website}/scope", TestClient.Scope(authorize: false)).GetAwaiter().GetResult();
            }
            return FakeWeb.Html(string.Concat(Enumerable.Range(0, 9).Select(i => $"<a href='/p{i}'>x</a>")));
        };

        var scan = await owner.StartAsync(website);
        await api.RunScansAsync();
        var after = await owner.GetAsync($"scans/{scan}");
        Assert.Equal("cancelled", after.GetProperty("status").GetString());
        Assert.True(requests <= 3, $"{requests} requests were sent");
        Assert.Empty((await owner.GetAsync($"scans/{scan}/findings")).EnumerateArray());
    }

    [Fact]
    public async Task A_failed_scan_says_why()
    {
        var owner = await TestClient.OwnerAsync(api);
        var domain = TestClient.NewDomain();
        api.Web.Sites[domain] = _ => new HttpResponseMessage(HttpStatusCode.InternalServerError)
        {
            Content = new StringContent(string.Concat(Enumerable.Range(0, 9).Select(i => $"<a href='/p{i}'>x</a>")), Encoding.UTF8, "text/html")
        };
        var website = await owner.ReadyWebsiteAsync(domain);
        var scan = await owner.StartAsync(website);
        await api.RunScansAsync();
        var failed = await owner.GetAsync($"scans/{scan}");
        Assert.Equal("failed", failed.GetProperty("status").GetString());
        Assert.Contains("5 server errors", failed.GetProperty("failureReason").GetString());
        Assert.Equal(5, api.Web.PathsOf(domain).Count());

        // the permission ran out while the scan was waiting
        scan = await owner.StartAsync(website);
        await api.DbAsync(db => db.WebsiteScopes.Where(s => s.WebsiteId == website)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.AuthorizationExpiresAt, DateTime.UtcNow.AddMinutes(-1))));
        await api.RunScansAsync();
        Assert.Contains("no longer valid", (await owner.GetAsync($"scans/{scan}")).GetProperty("failureReason").GetString());
        Assert.Equal(5, api.Web.PathsOf(domain).Count());
    }

    [Fact]
    public async Task A_scan_stops_when_the_authorization_ends()
    {
        var domain = TestClient.NewDomain();
        api.Web.Sites[domain] = _ => FakeWeb.Html(string.Concat(Enumerable.Range(0, 9).Select(i => $"<a href='/p{i}'>x</a>")));
        var owner = await TestClient.OwnerAsync(api);
        var website = await owner.ReadyWebsiteAsync(domain);
        var scan = await owner.StartAsync(website);
        await api.DbAsync(db => db.WebsiteScopes.Where(s => s.WebsiteId == website)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.AuthorizationExpiresAt, DateTime.UtcNow.AddSeconds(2))));

        await api.RunScansAsync();
        var stopped = await owner.GetAsync($"scans/{scan}");
        Assert.Equal("failed", stopped.GetProperty("status").GetString());
        Assert.Contains("authorization ended", stopped.GetProperty("failureReason").GetString());
        Assert.InRange(api.Web.PathsOf(domain).Count(), 1, 8);
    }

    [Fact]
    public async Task A_page_that_never_ends_does_not_hold_the_scan()
    {
        var domain = TestClient.NewDomain();
        api.Web.Sites[domain] = _ => FakeWeb.Stuck();
        var owner = await TestClient.OwnerAsync(api);
        var scan = await owner.StartAsync(await owner.ReadyWebsiteAsync(domain));

        var started = DateTime.UtcNow;
        await api.RunScansAsync();
        Assert.InRange((DateTime.UtcNow - started).TotalSeconds, 0, 15);
        Assert.Contains("could be opened", (await owner.GetAsync($"scans/{scan}")).GetProperty("failureReason").GetString());
    }

    [Fact]
    public async Task A_weekly_scan_repeats_until_it_is_stopped()
    {
        var domain = TestClient.NewDomain();
        api.Web.Sites[domain] = FakeWeb.Safe;
        var owner = await TestClient.OwnerAsync(api);
        var website = await owner.ReadyWebsiteAsync(domain);
        await owner.StartAsync(website, "weekly");
        await api.RunScansAsync();

        async Task<int> CyclesAfterAWeekAsync()
        {
            await api.DbAsync(db => db.Websites.Where(w => w.Id == website && w.NextScanAt != null)
                .ExecuteUpdateAsync(s => s.SetProperty(w => w.NextScanAt, DateTime.UtcNow.AddMinutes(-1))));
            // two servers at the same moment
            await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => api.InScopeAsync(async services =>
            {
                await services.GetRequiredService<ScanProcessor>().QueueDueScansAsync(CancellationToken.None);
                return true;
            })));
            await api.RunScansAsync();
            return (await owner.GetAsync($"websites/{website}/scans")).GetArrayLength();
        }

        Assert.Equal(2, await CyclesAfterAWeekAsync());
        Assert.True((await owner.GetAsync($"websites/{website}")).GetProperty("nextScanAt").GetDateTime() > DateTime.UtcNow.AddDays(6));
        await owner.SendAsync(HttpMethod.Delete, $"websites/{website}/schedule");
        Assert.Equal(2, await CyclesAfterAWeekAsync());
    }

    [Fact]
    public async Task The_report_and_the_expert_request()
    {
        var domain = TestClient.NewDomain();
        api.Web.Sites[domain] = request => request.RequestUri!.Scheme == "http" ? FakeWeb.Safe(request) : FakeWeb.Html("hi");
        var owner = await TestClient.OwnerAsync(api);
        var engineer = await owner.InviteAsync("security_engineer");
        var website = await owner.ReadyWebsiteAsync(domain);
        var scan = await engineer.ScanAsync(website);

        var report = (await owner.GetAsync($"scans/{scan}/report")).GetProperty("report");
        Assert.Equal(2, report.GetProperty("executiveSummary").GetProperty("medium").GetInt32());
        Assert.StartsWith("The scan found 4 open problems.", report.GetProperty("executiveSummary").GetProperty("text").GetString());

        await owner.SendAsync(HttpMethod.Put, "account/profile", new { fullName = "Mona Adel", organizationName = "شركة النور 日本" });
        var pdf = await owner.RawAsync(HttpMethod.Get, $"scans/{scan}/report/pdf");
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType!.MediaType);
        var bytes = await pdf.Content.ReadAsByteArrayAsync();
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));

        await owner.RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, $"scans/{scan}/expert-review", new { brief = "short" });
        var brief = new { brief = "Please check if these can be used together." };
        var review = await engineer.SendAsync(HttpMethod.Post, $"scans/{scan}/expert-review", brief, HttpStatusCode.Created);
        Assert.Equal("submitted", review.GetProperty("status").GetString());
        await owner.RefusedAsync(HttpStatusCode.Conflict, HttpMethod.Post, $"scans/{scan}/expert-review", brief);

        // the member leaves, the request stays
        var id = (await owner.GetAsync("organization/members")).GetProperty("members").EnumerateArray()
            .Single(m => m.GetProperty("role").GetString() == "security_engineer").GetProperty("id").GetGuid();
        await owner.SendAsync(HttpMethod.Delete, $"organization/members/{id}");
        Assert.Equal(JsonValueKind.Null, Assert.Single((await owner.GetAsync("expert-reviews")).EnumerateArray()).GetProperty("requestedBy").ValueKind);
    }
}
