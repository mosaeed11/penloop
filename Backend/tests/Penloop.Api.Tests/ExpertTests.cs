using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Penloop.Api.Tests;

[Collection("api")]
public class ExpertTests(ApiFactory api)
{
    private async Task<TestClient> ExpertAsync()
    {
        var expert = await TestClient.OwnerAsync(api);
        await api.DbAsync(db => db.Users.Where(u => u.Email == expert.Email).ExecuteUpdateAsync(s => s.SetProperty(u => u.IsExpert, true)));
        return expert;
    }

    [Fact]
    public async Task An_expert_takes_a_request_talks_to_the_client_and_finishes_it()
    {
        var domain = TestClient.NewDomain();
        api.Web.Sites[domain] = FakeWeb.Safe;
        var owner = await TestClient.OwnerAsync(api);
        var scan = await owner.ScanAsync(await owner.ReadyWebsiteAsync(domain));
        var id = (await owner.SendAsync(HttpMethod.Post, $"scans/{scan}/expert-review", new { brief = "Please look at the login." }, HttpStatusCode.Created)).GetProperty("id").GetGuid();
        await owner.SendAsync(HttpMethod.Post, $"expert-reviews/{id}/messages", new { body = "It changed last week." }, HttpStatusCode.Created);

        // the owner of an organization is not an expert
        foreach (var (method, path, body) in new (HttpMethod, string, object?)[]
        {
            (HttpMethod.Get, "expert/reviews", null),
            (HttpMethod.Get, $"expert/reviews/{id}", null),
            (HttpMethod.Post, $"expert/reviews/{id}/take", null),
            (HttpMethod.Post, $"expert/reviews/{id}/messages", new { body = "Hi" }),
            (HttpMethod.Post, $"expert/reviews/{id}/complete", new { finalNotes = "Everything is fine." })
        })
        {
            await owner.RefusedAsync(HttpStatusCode.Forbidden, method, path, body);
        }

        var (expert, second) = (await ExpertAsync(), await ExpertAsync());
        Assert.Contains((await expert.GetAsync("expert/reviews?status=submitted")).EnumerateArray(), r => r.GetProperty("id").GetGuid() == id);
        await expert.RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Get, "expert/reviews?status=1");
        await expert.RefusedAsync(HttpStatusCode.Conflict, HttpMethod.Post, $"expert/reviews/{id}/messages", new { body = "Not taken yet" });

        var taken = await Task.WhenAll(new[] { expert, second }.Select(e => e.RawAsync(HttpMethod.Post, $"expert/reviews/{id}/take")));
        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], taken.Select(t => t.StatusCode).Order());
        var (winner, loser) = taken[0].IsSuccessStatusCode ? (expert, second) : (second, expert);

        var desk = await winner.GetAsync($"expert/reviews/{id}");
        Assert.Equal(domain, desk.GetProperty("report").GetProperty("domain").GetString());
        Assert.Equal("It changed last week.", desk.GetProperty("messages")[0].GetProperty("body").GetString());

        await loser.RefusedAsync(HttpStatusCode.Conflict, HttpMethod.Post, $"expert/reviews/{id}/complete", new { finalNotes = "Not my review at all." });
        await winner.SendAsync(HttpMethod.Post, $"expert/reviews/{id}/messages", new { body = "Which login page?" }, HttpStatusCode.Created);
        Assert.Equal([false, true], (await owner.GetAsync($"expert-reviews/{id}")).GetProperty("messages").EnumerateArray().Select(m => m.GetProperty("isFromExpert").GetBoolean()));

        await winner.SendAsync(HttpMethod.Post, $"expert/reviews/{id}/complete", new { finalNotes = "The login is safe." });
        var review = (await owner.GetAsync($"expert-reviews/{id}")).GetProperty("review");
        Assert.Equal("completed", review.GetProperty("status").GetString());
        Assert.Equal("The login is safe.", review.GetProperty("finalNotes").GetString());
        Assert.Contains(domain, api.Mail.To(owner.Email).Single().Subject);
        await owner.RefusedAsync(HttpStatusCode.Conflict, HttpMethod.Post, $"expert-reviews/{id}/messages", new { body = "Too late" });
        await winner.RefusedAsync(HttpStatusCode.Conflict, HttpMethod.Post, $"expert/reviews/{id}/complete", new { finalNotes = "Changed my mind." });

        // being an expert does not open the client's own routes
        await winner.RefusedAsync(HttpStatusCode.NotFound, HttpMethod.Get, $"scans/{scan}/report");
        await winner.RefusedAsync(HttpStatusCode.NotFound, HttpMethod.Get, $"expert-reviews/{id}");
    }

    [Fact]
    public async Task Messages_sent_in_the_same_second_keep_their_order()
    {
        var domain = TestClient.NewDomain();
        api.Web.Sites[domain] = FakeWeb.Safe;
        var owner = await TestClient.OwnerAsync(api);
        var scan = await owner.ScanAsync(await owner.ReadyWebsiteAsync(domain));
        var review = await owner.SendAsync(HttpMethod.Post, $"scans/{scan}/expert-review", new { brief = "Please look at the login." }, HttpStatusCode.Created);
        var path = $"expert-reviews/{review.GetProperty("id").GetGuid()}";

        var sent = Enumerable.Range(1, 12).Select(i => $"Message {i}").ToList();
        foreach (var body in sent)
        {
            await owner.SendAsync(HttpMethod.Post, $"{path}/messages", new { body }, HttpStatusCode.Created);
        }

        Assert.Equal(sent, (await owner.GetAsync(path)).GetProperty("messages").EnumerateArray().Select(m => m.GetProperty("body").GetString()));
    }

    [Fact]
    public async Task Only_the_expert_plan_has_expert_reviews()
    {
        var domain = TestClient.NewDomain();
        api.Web.Sites[domain] = FakeWeb.Safe;
        var owner = await TestClient.OwnerAsync(api, "advanced");
        var scan = await owner.ScanAsync(await owner.ReadyWebsiteAsync(domain));
        var brief = new { brief = "Please look at the login." };
        Assert.Contains("Expert / Hybrid", await owner.RefusedAsync(HttpStatusCode.Forbidden, HttpMethod.Post, $"scans/{scan}/expert-review", brief));

        await owner.SendAsync(HttpMethod.Post, "billing/subscribe", new { planTier = "expert_hybrid", billingCycle = "monthly" });
        await owner.SendAsync(HttpMethod.Post, $"scans/{scan}/expert-review", brief, HttpStatusCode.Created);
    }

    [Fact]
    public async Task The_sign_in_answer_says_who_is_an_expert()
    {
        var expert = await ExpertAsync();
        async Task<JsonElement> LoginAsync(string email) =>
            (await TestClient.Anonymous(api).SendAsync(HttpMethod.Post, "auth/login", new { email, password = TestClient.Password })).GetProperty("user");
        Assert.True((await LoginAsync(expert.Email)).GetProperty("isExpert").GetBoolean());
        Assert.False((await LoginAsync((await TestClient.OwnerAsync(api)).Email)).GetProperty("isExpert").GetBoolean());
    }
}
