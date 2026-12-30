using System.Net;

namespace Penloop.Api.Tests;

[Collection("api")]
public class AccountTests(ApiFactory api)
{
    [Fact]
    public async Task Sessions_can_be_seen_and_ended()
    {
        var laptop = await TestClient.OwnerAsync(api);
        var phone = TestClient.Anonymous(api);
        phone.UseToken(await phone.SendAsync(HttpMethod.Post, "auth/login", new { email = laptop.Email, password = TestClient.Password }));

        var sessions = (await laptop.GetAsync("account/sessions")).EnumerateArray().ToList();
        Assert.Equal(2, sessions.Count);
        var other = sessions.Single(s => !s.GetProperty("isCurrent").GetBoolean()).GetProperty("id").GetGuid();

        var stranger = await TestClient.OwnerAsync(api);
        await stranger.RefusedAsync(HttpStatusCode.NotFound, HttpMethod.Delete, $"account/sessions/{other}");

        await laptop.SendAsync(HttpMethod.Delete, $"account/sessions/{other}");
        await phone.RefusedAsync(HttpStatusCode.Unauthorized, HttpMethod.Get, "account/profile");

        phone.UseToken(await phone.SendAsync(HttpMethod.Post, "auth/login", new { email = laptop.Email, password = TestClient.Password }));
        await laptop.SendAsync(HttpMethod.Delete, "account/sessions");
        await phone.RefusedAsync(HttpStatusCode.Unauthorized, HttpMethod.Get, "account/profile");
        await laptop.GetAsync("account/profile");
    }

    [Fact]
    public async Task Only_the_owner_renames_the_organization()
    {
        var owner = await TestClient.OwnerAsync(api);
        var viewer = await owner.InviteAsync("viewer");
        await viewer.RefusedAsync(HttpStatusCode.Forbidden, HttpMethod.Put, "account/profile", new { fullName = "Karim", organizationName = "Mine" });
        await viewer.SendAsync(HttpMethod.Put, "account/profile", new { fullName = "Karim Ali" });

        var profile = await owner.SendAsync(HttpMethod.Put, "account/profile", new { fullName = "Mona A.", organizationName = "Acme Corp" });
        Assert.Equal("Acme Corp", profile.GetProperty("organization").GetProperty("name").GetString());
    }

    [Fact]
    public async Task Members_are_invited_changed_and_removed()
    {
        var owner = await TestClient.OwnerAsync(api);
        var admin = await owner.InviteAsync("admin");
        var viewer = await admin.InviteAsync("viewer");

        var members = (await owner.GetAsync("organization/members")).GetProperty("members").EnumerateArray().ToList();
        Guid Id(string email) => members.Single(m => m.GetProperty("email").GetString() == email).GetProperty("id").GetGuid();
        Assert.Equal(3, members.Count);

        await admin.RefusedAsync(HttpStatusCode.Forbidden, HttpMethod.Post, "organization/members/invite", new { email = TestClient.NewEmail(), role = "admin" });
        await owner.RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "organization/members/invite", new { email = TestClient.NewEmail(), role = "owner" });
        await admin.RefusedAsync(HttpStatusCode.Forbidden, HttpMethod.Delete, $"organization/members/{Id(owner.Email)}");
        await admin.RefusedAsync(HttpStatusCode.Forbidden, HttpMethod.Patch, $"organization/members/{Id(admin.Email)}", new { role = "viewer" });
        await viewer.RefusedAsync(HttpStatusCode.Forbidden, HttpMethod.Post, "organization/members/invite", new { email = TestClient.NewEmail(), role = "viewer" });

        // the new role works at once, with the token the member already has
        await viewer.RefusedAsync(HttpStatusCode.Forbidden, HttpMethod.Post, "websites", new { name = "Shop", domain = TestClient.NewDomain() });
        await owner.SendAsync(HttpMethod.Patch, $"organization/members/{Id(viewer.Email)}", new { role = "admin" });
        await viewer.AddWebsiteAsync(TestClient.NewDomain());

        await owner.SendAsync(HttpMethod.Delete, $"organization/members/{Id(viewer.Email)}");
        await viewer.RefusedAsync(HttpStatusCode.Unauthorized, HttpMethod.Get, "websites");

        var stranger = await TestClient.OwnerAsync(api);
        await stranger.RefusedAsync(HttpStatusCode.NotFound, HttpMethod.Delete, $"organization/members/{Id(admin.Email)}");
    }

    [Fact]
    public async Task An_invitation_works_once_and_a_new_one_replaces_it()
    {
        var owner = await TestClient.OwnerAsync(api);
        var email = TestClient.NewEmail();
        async Task<string> InviteAsync()
        {
            var invitation = await owner.SendAsync(HttpMethod.Post, "organization/members/invite", new { email, role = "security_engineer" }, HttpStatusCode.Created);
            var token = api.Mail.Token(email);
            Assert.DoesNotContain(token, invitation.ToString()); // only the invited address gets it
            return token;
        }
        object Accept(string token) => new { token, fullName = "Karim Samy", password = TestClient.Password };

        var old = await InviteAsync();
        var current = await InviteAsync();
        Assert.Single((await owner.GetAsync("organization/members")).GetProperty("pendingInvitations").EnumerateArray());

        var member = TestClient.Anonymous(api);
        await member.RefusedAsync(HttpStatusCode.NotFound, HttpMethod.Post, "auth/accept-invitation", Accept(old));
        var joined = await member.SendAsync(HttpMethod.Post, "auth/accept-invitation", Accept(current), HttpStatusCode.Created);
        Assert.Equal("security_engineer", joined.GetProperty("user").GetProperty("role").GetString());
        await member.RefusedAsync(HttpStatusCode.NotFound, HttpMethod.Post, "auth/accept-invitation", Accept(current));
        await owner.RefusedAsync(HttpStatusCode.Conflict, HttpMethod.Post, "organization/members/invite", new { email, role = "viewer" });
    }

    [Fact]
    public async Task Plans_are_public_and_their_limits_apply()
    {
        var plans = (await TestClient.Anonymous(api).GetAsync("billing/plans")).EnumerateArray().ToList();
        Assert.Equal(["basic", "advanced", "expert_hybrid"], plans.Select(p => p.GetProperty("tier").GetString()));

        var owner = await TestClient.OwnerAsync(api, "basic");
        var website = await owner.ReadyWebsiteAsync(TestClient.NewDomain());
        Assert.Contains("Upgrade", await owner.RefusedAsync(HttpStatusCode.Forbidden, HttpMethod.Post, "websites", new { name = "Two", domain = TestClient.NewDomain() }));
        await owner.RefusedAsync(HttpStatusCode.Forbidden, HttpMethod.Post, $"websites/{website}/scans", new { cadence = "weekly" });

        var advanced = await owner.SendAsync(HttpMethod.Post, "billing/subscribe", new { planTier = "advanced", billingCycle = "monthly" });
        Assert.Equal(350, advanced.GetProperty("pricePerMonth").GetInt32());
        await owner.StartAsync(website, "weekly");
        await owner.AddWebsiteAsync(TestClient.NewDomain());
        await owner.RefusedAsync(HttpStatusCode.Conflict, HttpMethod.Post, "billing/subscribe", new { planTier = "basic", billingCycle = "monthly" });
        await owner.RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "billing/subscribe", new { planTier = "advanced" }); // both are required

        var admin = await owner.InviteAsync("admin");
        await admin.RefusedAsync(HttpStatusCode.Forbidden, HttpMethod.Post, "billing/subscribe", new { planTier = "basic", billingCycle = "monthly" });
        await api.RunScansAsync();
    }
}
