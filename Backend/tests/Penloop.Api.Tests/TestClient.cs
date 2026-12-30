using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Penloop.Api.Tests;

/// <summary>A signed-in user, and short ways to call the API and read its ApiResponse.</summary>
public sealed class TestClient(ApiFactory api, HttpClient http)
{
    public const string Password = "correct horse battery";

    public ApiFactory Api { get; } = api;
    public HttpClient Http { get; } = http;
    public string Email { get; private set; } = "";

    public static string NewEmail() => $"user-{Guid.NewGuid():N}@example.com";

    public static TestClient Anonymous(ApiFactory api) =>
        new(api, api.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false }));

    /// <summary>A new organization and its owner.</summary>
    public static async Task<TestClient> OwnerAsync(ApiFactory api, string plan = "expert_hybrid")
    {
        var client = Anonymous(api);
        client.Email = NewEmail();
        client.UseToken(await client.SendAsync(HttpMethod.Post, "auth/register",
            new { fullName = "Mona Adel", email = client.Email, organizationName = "Acme", password = Password }, HttpStatusCode.Created));
        if (plan != "basic")
        {
            await client.SendAsync(HttpMethod.Post, "billing/subscribe", new { planTier = plan, billingCycle = "annual" });
        }
        return client;
    }

    public async Task<TestClient> InviteAsync(string role)
    {
        var email = NewEmail();
        var invited = await SendAsync(HttpMethod.Post, "organization/members/invite", new { email, role }, HttpStatusCode.Created);
        var member = Anonymous(Api);
        member.Email = email;
        member.UseToken(await member.SendAsync(HttpMethod.Post, "auth/accept-invitation",
            new { token = invited.GetProperty("token").GetString(), fullName = "Karim Samy", password = Password }, HttpStatusCode.Created));
        return member;
    }

    public void UseToken(JsonElement auth) =>
        Http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.GetProperty("accessToken").GetString());

    public Task<HttpResponseMessage> RawAsync(HttpMethod method, string path, object? body = null) =>
        Http.SendAsync(new HttpRequestMessage(method, $"/api/v1/{path}") { Content = body is null ? null : JsonContent.Create(body) });

    /// <summary>Checks the status and returns "data".</summary>
    public async Task<JsonElement> SendAsync(HttpMethod method, string path, object? body = null, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var response = await RawAsync(method, path, body);
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"{method} {path}: expected {expected}, got {response.StatusCode}: {text}");
        var json = JsonDocument.Parse(text).RootElement;
        Assert.True(json.GetProperty("success").GetBoolean());
        return json.GetProperty("data");
    }

    public Task<JsonElement> GetAsync(string path) => SendAsync(HttpMethod.Get, path);

    /// <summary>Checks that the call is refused with this status, in the shape every client reads, and returns the message.</summary>
    public async Task<string> RefusedAsync(HttpStatusCode expected, HttpMethod method, string path, object? body = null)
    {
        var response = await RawAsync(method, path, body);
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"{method} {path}: expected {expected}, got {response.StatusCode}: {text}");
        var json = JsonDocument.Parse(text).RootElement;
        Assert.False(json.GetProperty("success").GetBoolean());
        return json.GetProperty("message").GetString()!;
    }

    public static string NewDomain() => $"site-{Guid.NewGuid():N}.example.com";

    public async Task<Guid> AddWebsiteAsync(string domain) =>
        (await SendAsync(HttpMethod.Post, "websites", new { name = "Shop", domain }, HttpStatusCode.Created)).GetProperty("id").GetGuid();

    /// <summary>A website that is verified and authorized, ready to scan.</summary>
    public async Task<Guid> ReadyWebsiteAsync(string domain, string[]? included = null, string[]? excluded = null, string level = "passive")
    {
        var id = await AddWebsiteAsync(domain);
        await VerifyAsync(id);
        await SendAsync(HttpMethod.Put, $"websites/{id}/scope", Scope(included, excluded, level));
        return id;
    }

    public async Task VerifyAsync(Guid id)
    {
        var record = (await GetAsync($"websites/{id}")).GetProperty("dnsRecord");
        Api.Dns.Records[record.GetProperty("host").GetString()!] = record.GetProperty("value").GetString()!;
        var website = await SendAsync(HttpMethod.Post, $"websites/{id}/verify-dns");
        Assert.Equal("verified", website.GetProperty("verificationStatus").GetString());
    }

    public static object Scope(string[]? included = null, string[]? excluded = null, string level = "passive", bool authorize = true) => new
    {
        includedPaths = included ?? ["/*"],
        excludedPaths = excluded ?? [],
        testLevel = level,
        authorizationExpiresAt = DateTime.UtcNow.AddDays(90),
        authorize
    };

    public async Task<Guid> StartAsync(Guid websiteId, string cadence = "one_time") =>
        (await SendAsync(HttpMethod.Post, $"websites/{websiteId}/scans", new { cadence }, HttpStatusCode.Created)).GetProperty("id").GetGuid();

    /// <summary>Starts a scan, runs it and checks that it completed.</summary>
    public async Task<Guid> ScanAsync(Guid websiteId)
    {
        var id = await StartAsync(websiteId);
        await Api.RunScansAsync();
        Assert.Equal("completed", (await GetAsync($"scans/{id}")).GetProperty("status").GetString());
        return id;
    }
}
