using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Penloop.Infrastructure.Security;

namespace Penloop.Api.Tests;

[Collection("api")]
public class AuthTests(ApiFactory api)
{
    private static object Login(string email, string password = TestClient.Password, string? twoFactorCode = null) => new { email, password, twoFactorCode };

    [Fact]
    public async Task The_sign_up_page_of_the_website_works()
    {
        var client = TestClient.Anonymous(api);
        var email = TestClient.NewEmail();
        var response = await client.RawAsync(HttpMethod.Post, "auth/register",
            new { fullName = "Mona Adel", email = email.ToUpperInvariant(), organizationName = "Acme", password = TestClient.Password });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var cookie = response.Headers.GetValues("Set-Cookie").Single();
        Assert.Contains("httponly", cookie);
        Assert.Contains("secure", cookie);
        Assert.Contains("samesite=lax", cookie);

        var data = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal(JsonValueKind.Null, data.GetProperty("refreshToken").ValueKind); // the browser has it in the cookie
        Assert.Equal("owner", data.GetProperty("user").GetProperty("role").GetString());
        Assert.Equal(email, data.GetProperty("user").GetProperty("email").GetString());

        Assert.Contains("already exists", await client.RefusedAsync(HttpStatusCode.Conflict, HttpMethod.Post, "auth/register",
            new { fullName = "Other", email, organizationName = "Other", password = TestClient.Password }));
    }

    [Fact]
    public async Task Wrong_input_names_the_field()
    {
        var client = TestClient.Anonymous(api);
        var response = await client.RawAsync(HttpMethod.Post, "auth/register",
            new { fullName = "Mona", email = "not an email", organizationName = "Acme", password = "short" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.False(json.GetProperty("success").GetBoolean());
        Assert.Equal("Use a password of at least 12 characters.", json.GetProperty("errors").GetProperty("password")[0].GetString());
        Assert.True(json.GetProperty("errors").TryGetProperty("email", out _));
    }

    [Fact]
    public async Task Broken_json_does_not_show_our_types()
    {
        var client = await TestClient.OwnerAsync(api);
        var response = await client.RawAsync(HttpMethod.Post, "billing/subscribe", new { planTier = "gold", billingCycle = "annual" });
        var text = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.DoesNotContain("Penloop.", text);
        Assert.Contains("planTier", text);
    }

    [Fact]
    public async Task A_wrong_password_and_an_unknown_email_look_the_same()
    {
        var owner = await TestClient.OwnerAsync(api);
        var client = TestClient.Anonymous(api);
        var wrong = await client.RefusedAsync(HttpStatusCode.Unauthorized, HttpMethod.Post, "auth/login", Login(owner.Email, "wrong password 1"));
        var unknown = await client.RefusedAsync(HttpStatusCode.Unauthorized, HttpMethod.Post, "auth/login", Login(TestClient.NewEmail()));
        Assert.Equal(wrong, unknown);
    }

    [Fact]
    public async Task Guessing_one_account_is_stopped()
    {
        var owner = await TestClient.OwnerAsync(api);
        var client = TestClient.Anonymous(api);
        for (var i = 0; i < 20; i++)
        {
            await client.RefusedAsync(HttpStatusCode.Unauthorized, HttpMethod.Post, "auth/login", Login(owner.Email, $"wrong password {i}"));
        }
        await client.RefusedAsync(HttpStatusCode.TooManyRequests, HttpMethod.Post, "auth/login", Login(owner.Email));
    }

    [Fact]
    public async Task A_refresh_token_works_once()
    {
        var owner = await TestClient.OwnerAsync(api);
        var mobile = TestClient.Anonymous(api);
        mobile.Http.DefaultRequestHeaders.Add("X-Client", "mobile");

        var first = await mobile.SendAsync(HttpMethod.Post, "auth/login", Login(owner.Email));
        var token = first.GetProperty("refreshToken").GetString();
        var second = await mobile.SendAsync(HttpMethod.Post, "auth/refresh", new { refreshToken = token });
        Assert.NotEqual(token, second.GetProperty("refreshToken").GetString());
        await mobile.RefusedAsync(HttpStatusCode.Unauthorized, HttpMethod.Post, "auth/refresh", new { refreshToken = token });

        var stored = await api.DbAsync(db => db.UserSessions.Select(s => s.RefreshToken).ToListAsync());
        Assert.DoesNotContain(second.GetProperty("refreshToken").GetString(), stored);
    }

    [Fact]
    public async Task The_browser_refreshes_with_its_cookie_and_logout_ends_the_access_token_too()
    {
        var owner = await TestClient.OwnerAsync(api); // this client keeps cookies like a browser
        owner.UseToken(await owner.SendAsync(HttpMethod.Post, "auth/refresh"));
        await owner.GetAsync("account/profile");

        await owner.SendAsync(HttpMethod.Post, "auth/logout");
        await owner.RefusedAsync(HttpStatusCode.Unauthorized, HttpMethod.Get, "account/profile");
        await owner.RefusedAsync(HttpStatusCode.Unauthorized, HttpMethod.Post, "auth/refresh");
    }

    [Fact]
    public async Task A_script_cannot_get_the_cookie_token_by_acting_as_the_mobile_app()
    {
        var owner = await TestClient.OwnerAsync(api);
        owner.Http.DefaultRequestHeaders.Add("X-Client", "mobile");
        var answer = await owner.SendAsync(HttpMethod.Post, "auth/refresh"); // no body, so the token came from the cookie
        Assert.Equal(JsonValueKind.Null, answer.GetProperty("refreshToken").ValueKind);
        await owner.SendAsync(HttpMethod.Post, "auth/refresh"); // and the cookie was renewed
    }

    [Fact]
    public async Task An_email_that_only_looks_the_same_is_another_email()
    {
        var owner = await TestClient.OwnerAsync(api);
        var lookalike = owner.Email.Replace("example", "exämple");
        var client = TestClient.Anonymous(api);

        await client.SendAsync(HttpMethod.Post, "auth/forgot-password", new { email = lookalike });
        Assert.Empty(api.Mail.To(lookalike));
        Assert.Empty(api.Mail.To(owner.Email));
        await client.RefusedAsync(HttpStatusCode.Unauthorized, HttpMethod.Post, "auth/login", Login(lookalike));
    }

    [Fact]
    public async Task Two_factor_from_setup_to_off()
    {
        var owner = await TestClient.OwnerAsync(api);
        var setup = await owner.SendAsync(HttpMethod.Post, "account/2fa/configure");
        var secret = TwoFactorService.FromBase32(setup.GetProperty("secret").GetString()!);
        string Code(int stepsAhead = 0) => TwoFactorService.Code(secret, DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30 + stepsAhead);

        // not confirmed yet, so signing in does not ask for it
        Assert.False((await TestClient.Anonymous(api).SendAsync(HttpMethod.Post, "auth/login", Login(owner.Email))).GetProperty("twoFactorRequired").GetBoolean());

        await owner.RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "account/2fa/confirm", new { code = "abcdef" });
        var used = Code();
        var recovery = (await owner.SendAsync(HttpMethod.Post, "account/2fa/confirm", new { code = used })).GetProperty("recoveryCodes");
        Assert.Equal(8, recovery.GetArrayLength());
        await owner.RefusedAsync(HttpStatusCode.Conflict, HttpMethod.Post, "account/2fa/configure");

        var client = TestClient.Anonymous(api);
        var asked = await client.SendAsync(HttpMethod.Post, "auth/login", Login(owner.Email));
        Assert.True(asked.GetProperty("twoFactorRequired").GetBoolean());
        Assert.Equal(JsonValueKind.Null, asked.GetProperty("accessToken").ValueKind);

        await client.RefusedAsync(HttpStatusCode.Unauthorized, HttpMethod.Post, "auth/login", Login(owner.Email, twoFactorCode: used)); // already used
        await client.SendAsync(HttpMethod.Post, "auth/login", Login(owner.Email, twoFactorCode: Code(1)));

        var recoveryCode = recovery[0].GetString();
        await client.SendAsync(HttpMethod.Post, "auth/login", Login(owner.Email, twoFactorCode: recoveryCode));
        await client.RefusedAsync(HttpStatusCode.Unauthorized, HttpMethod.Post, "auth/login", Login(owner.Email, twoFactorCode: recoveryCode));
        Assert.Equal(7, (await owner.GetAsync("account/profile")).GetProperty("recoveryCodesLeft").GetInt32());

        await owner.SendAsync(HttpMethod.Post, "account/2fa/disable", new { code = recovery[1].GetString() });
        Assert.False((await owner.GetAsync("account/profile")).GetProperty("twoFactorEnabled").GetBoolean());
    }

    [Fact]
    public async Task A_forgotten_password_is_changed_with_the_link_in_the_email()
    {
        var owner = await TestClient.OwnerAsync(api);
        var client = TestClient.Anonymous(api);
        Task<string> ResetAsync(string token) => client.RefusedAsync(HttpStatusCode.BadRequest, HttpMethod.Post, "auth/reset-password", new { token, password = "a new long password" });

        var unknown = TestClient.NewEmail();
        var answers = new List<string>();
        foreach (var email in new[] { owner.Email, unknown, owner.Email })
        {
            var response = await client.RawAsync(HttpMethod.Post, "auth/forgot-password", new { email });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            answers.Add(await response.Content.ReadAsStringAsync());
        }
        Assert.Single(answers.Distinct());
        Assert.Empty(api.Mail.To(unknown));
        Assert.Single(api.Mail.To(owner.Email)); // the second request came too soon

        var token = api.Mail.Token(owner.Email);
        Assert.DoesNotContain(token, await api.DbAsync(db => db.Users.Where(u => u.Email == owner.Email).Select(u => u.PasswordResetToken).SingleAsync()));
        await ResetAsync("wrong");
        await client.SendAsync(HttpMethod.Post, "auth/reset-password", new { token, password = "a new long password" });

        await owner.RefusedAsync(HttpStatusCode.Unauthorized, HttpMethod.Get, "account/profile"); // signed out everywhere
        await client.RefusedAsync(HttpStatusCode.Unauthorized, HttpMethod.Post, "auth/login", Login(owner.Email));
        await client.SendAsync(HttpMethod.Post, "auth/login", Login(owner.Email, "a new long password"));
        await ResetAsync(token); // works once

        await client.SendAsync(HttpMethod.Post, "auth/forgot-password", new { email = owner.Email });
        await api.DbAsync(db => db.Users.Where(u => u.Email == owner.Email).ExecuteUpdateAsync(s => s.SetProperty(u => u.PasswordResetExpiresAt, DateTime.UtcNow.AddMinutes(-1))));
        await ResetAsync(api.Mail.Token(owner.Email));
    }

    [Theory]
    [InlineData("account/profile")]
    [InlineData("websites")]
    [InlineData("expert-reviews")]
    [InlineData("organization/members")]
    public async Task Everything_else_needs_a_token(string path) =>
        Assert.Equal("Please sign in first.", await TestClient.Anonymous(api).RefusedAsync(HttpStatusCode.Unauthorized, HttpMethod.Get, path));
}
