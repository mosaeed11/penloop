using System.Net;

namespace Penloop.Api.Tests;

[Collection("api")]
public class WebsiteTests(ApiFactory api)
{
    [Fact]
    public async Task A_domain_is_verified_by_its_txt_record()
    {
        var owner = await TestClient.OwnerAsync(api);
        var domain = TestClient.NewDomain();
        var id = await owner.AddWebsiteAsync($"https://{domain.ToUpperInvariant()}/login");
        await owner.RefusedAsync(HttpStatusCode.Conflict, HttpMethod.Post, "websites", new { name = "Again", domain });
        await owner.RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "websites", new { name = "Local", domain = "localhost" });

        async Task<string?> CheckAsync() => (await owner.SendAsync(HttpMethod.Post, $"websites/{id}/verify-dns")).GetProperty("verificationStatus").GetString();
        api.Dns.Down = true;
        Assert.Equal("pending", await CheckAsync()); // DNS did not answer, which proves nothing
        api.Dns.Down = false;
        Assert.Equal("failed", await CheckAsync());
        api.Dns.Records[$"penloop-challenge.{domain}"] = "penloop-verify-of-someone-else";
        Assert.Equal("failed", await CheckAsync());
        await owner.VerifyAsync(id);
    }

    [Fact]
    public async Task Nothing_is_tested_without_verification_and_permission()
    {
        var owner = await TestClient.OwnerAsync(api);
        var domain = TestClient.NewDomain();
        var id = await owner.AddWebsiteAsync(domain);

        await owner.RefusedAsync(HttpStatusCode.Conflict, HttpMethod.Put, $"websites/{id}/scope", TestClient.Scope());
        Assert.Contains("Verify", await owner.RefusedAsync(HttpStatusCode.Conflict, HttpMethod.Post, $"websites/{id}/scans"));
        await owner.VerifyAsync(id);
        Assert.Contains("authorization", await owner.RefusedAsync(HttpStatusCode.Conflict, HttpMethod.Post, $"websites/{id}/scans"));

        await owner.SendAsync(HttpMethod.Put, $"websites/{id}/scope", TestClient.Scope(authorize: false));
        Assert.False((await owner.GetAsync($"websites/{id}")).GetProperty("canStartScan").GetBoolean());
        await owner.RefusedAsync(HttpStatusCode.Conflict, HttpMethod.Post, $"websites/{id}/scans");

        await owner.RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Put, $"websites/{id}/scope", TestClient.Scope(["https://google.com/*"]));
        await owner.RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Put, $"websites/{id}/scope", TestClient.Scope([]));
        await owner.RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Put, $"websites/{id}/scope", new
        {
            includedPaths = new[] { "/*" }, testLevel = "passive", authorizationExpiresAt = DateTime.UtcNow.AddYears(3), authorize = true
        });

        var saved = await owner.SendAsync(HttpMethod.Put, $"websites/{id}/scope", TestClient.Scope(["/*"], ["/billing/*"]));
        Assert.True(saved.GetProperty("canStartScan").GetBoolean());
        Assert.Equal($"https://{domain}/billing/*", saved.GetProperty("scope").GetProperty("excludedPaths")[0].GetString());
    }

    [Fact]
    public async Task Another_organization_sees_nothing()
    {
        var owner = await TestClient.OwnerAsync(api);
        var domain = TestClient.NewDomain();
        api.Web.Sites[domain] = request => request.RequestUri!.Scheme == "http" ? FakeWeb.Safe(request) : FakeWeb.Html("hi");
        var website = await owner.ReadyWebsiteAsync(domain);
        var scan = await owner.ScanAsync(website);
        var finding = (await owner.GetAsync($"scans/{scan}/findings"))[0].GetProperty("id").GetGuid();

        var stranger = await TestClient.OwnerAsync(api);
        foreach (var (method, path, body) in new (HttpMethod, string, object?)[]
        {
            (HttpMethod.Get, $"websites/{website}", null),
            (HttpMethod.Delete, $"websites/{website}", null),
            (HttpMethod.Post, $"websites/{website}/verify-dns", null),
            (HttpMethod.Put, $"websites/{website}/scope", TestClient.Scope()),
            (HttpMethod.Post, $"websites/{website}/scans", null),
            (HttpMethod.Get, $"websites/{website}/scans", null),
            (HttpMethod.Delete, $"websites/{website}/schedule", null),
            (HttpMethod.Get, $"scans/{scan}", null),
            (HttpMethod.Post, $"scans/{scan}/cancel", null),
            (HttpMethod.Get, $"scans/{scan}/findings", null),
            (HttpMethod.Get, $"scans/{scan}/compare", null),
            (HttpMethod.Get, $"scans/{scan}/report", null),
            (HttpMethod.Get, $"scans/{scan}/report/pdf", null),
            (HttpMethod.Get, $"scans/{scan}/report/json", null),
            (HttpMethod.Post, $"scans/{scan}/expert-review", new { brief = "Please look at this scan." }),
            (HttpMethod.Get, $"findings/{finding}", null),
            (HttpMethod.Post, $"findings/{finding}/retest", null)
        })
        {
            await stranger.RefusedAsync(HttpStatusCode.NotFound, method, path, body);
        }
        Assert.Empty((await stranger.GetAsync("websites")).EnumerateArray());

        var viewer = await owner.InviteAsync("viewer");
        await viewer.GetAsync($"findings/{finding}");
        await viewer.RefusedAsync(HttpStatusCode.Forbidden, HttpMethod.Post, $"findings/{finding}/retest");
        await viewer.RefusedAsync(HttpStatusCode.Forbidden, HttpMethod.Post, $"websites/{website}/scans");

        await owner.SendAsync(HttpMethod.Delete, $"websites/{website}");
        await owner.RefusedAsync(HttpStatusCode.NotFound, HttpMethod.Get, $"scans/{scan}");
    }
}
