using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Penloop.Api.Features.Auth;
using Penloop.Infrastructure.Identity;

namespace Penloop.Api.Tests;

[Collection(ApiCollection.Name)]
public sealed class AuthEndpointsTests(ApiFactory factory)
{
    private const string Password = "Str0ng!Passw0rd";

    [Fact]
    public async Task Register_creates_user_and_organization_with_owner_role()
    {
        var client = factory.CreateHttpsClient();
        var email = NewEmail();

        var response = await RegisterAsync(client, email);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var token = await LoginForTokenAsync(client, email, Password);
        var me = await GetMeAsync(client, token);

        Assert.Equal(email, me.Email);
        Assert.Equal("client", me.AccountType);
        Assert.False(me.MfaEnabled);
        Assert.NotNull(me.Organization);
        Assert.Equal("owner", me.Organization!.Role);
        Assert.Equal("Acme Security", me.Organization.Name);
    }

    [Fact]
    public async Task Register_with_existing_email_returns_409()
    {
        var client = factory.CreateHttpsClient();
        var email = NewEmail();
        await RegisterAsync(client, email);

        var second = await RegisterAsync(client, email.ToUpperInvariant());

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Register_with_old_legal_version_returns_400()
    {
        var client = factory.CreateHttpsClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequest("Test User", NewEmail(), Password, "Acme Security", "not-the-current-version"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Register_with_weak_password_returns_field_errors()
    {
        var client = factory.CreateHttpsClient();
        var legal = await client.GetFromJsonAsync<LegalVersionResponse>("/api/v1/legal/current");

        var response = await client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequest("Test User", NewEmail(), "short", "Acme Security", legal!.Version));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.GetProperty("errors").TryGetProperty("password", out _));
    }

    [Fact]
    public async Task Wrong_password_returns_401_with_generic_message()
    {
        var client = factory.CreateHttpsClient();
        var email = NewEmail();
        await RegisterAsync(client, email);

        var wrongPassword = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, "Wrong!Passw0rd"));
        var unknownEmail = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(NewEmail(), Password));

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);
        Assert.Equal(await TitleOf(wrongPassword), await TitleOf(unknownEmail));
    }

    [Fact]
    public async Task Fifth_failed_login_blocks_even_the_right_password()
    {
        var client = factory.CreateHttpsClient();
        var email = NewEmail();
        await RegisterAsync(client, email);

        for (var i = 0; i < 5; i++)
        {
            var failed = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, "Wrong!Passw0rd"));
            Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);
        }

        var blocked = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, Password));
        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
    }

    [Fact]
    public async Task Logout_kills_this_session_but_not_other_devices()
    {
        var email = NewEmail();
        var laptop = factory.CreateHttpsClient();
        var phone = factory.CreateHttpsClient();
        await RegisterAsync(laptop, email);

        var laptopToken = await LoginForTokenAsync(laptop, email, Password);
        var phoneToken = await LoginForTokenAsync(phone, email, Password);

        var logout = await SendAuthorizedAsync(laptop, HttpMethod.Post, "/api/v1/auth/logout", laptopToken);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);

        var laptopMe = await SendAuthorizedAsync(laptop, HttpMethod.Get, "/api/v1/me", laptopToken);
        var phoneMe = await SendAuthorizedAsync(phone, HttpMethod.Get, "/api/v1/me", phoneToken);

        Assert.Equal(HttpStatusCode.Unauthorized, laptopMe.StatusCode);
        Assert.Equal(HttpStatusCode.OK, phoneMe.StatusCode);

        // the refresh cookie of the signed-out device is dead too
        var refresh = await laptop.PostAsync("/api/v1/auth/refresh", null);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }

    [Fact]
    public async Task Refresh_rotates_the_cookie_and_the_old_one_stops_working()
    {
        var client = factory.CreateHttpsClient();
        var email = NewEmail();
        await RegisterAsync(client, email);

        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, Password));
        var oldCookie = RefreshCookieOf(login);

        var refreshed = await client.PostAsync("/api/v1/auth/refresh", null);
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        var body = await refreshed.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.False(string.IsNullOrEmpty(body!.AccessToken));
        Assert.NotEqual(oldCookie, RefreshCookieOf(refreshed));

        // replaying the old refresh token right away (inside the grace window)
        var replayed = await RefreshWithCookieAsync(factory.CreateHttpsClient(), oldCookie);
        Assert.Equal(HttpStatusCode.Unauthorized, replayed.StatusCode);

        // inside the grace window the real session is left alone
        var stillWorks = await SendAuthorizedAsync(client, HttpMethod.Get, "/api/v1/me", body.AccessToken!);
        Assert.Equal(HttpStatusCode.OK, stillWorks.StatusCode);
    }

    [Fact]
    public async Task Reusing_an_old_refresh_token_revokes_the_whole_session()
    {
        // grace window off, so any second use counts as theft
        using var strictFactory = factory.WithWebHostBuilder(b => b.UseSetting("Jwt:RefreshReuseGraceSeconds", "0"));
        var victim = strictFactory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        var email = NewEmail();
        await RegisterAsync(victim, email);

        // the attacker copies the cookie, then the real user refreshes normally
        var login = await victim.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, Password));
        var stolenCookie = RefreshCookieOf(login);
        var refreshed = await victim.PostAsync("/api/v1/auth/refresh", null);
        var victimToken = (await refreshed.Content.ReadFromJsonAsync<LoginResponse>())!.AccessToken!;

        // later the attacker tries the copy
        var attacker = strictFactory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        var attempt = await RefreshWithCookieAsync(attacker, stolenCookie);
        Assert.Equal(HttpStatusCode.Unauthorized, attempt.StatusCode);

        // the session is gone for everyone: access token and the newest refresh cookie
        var me = await SendAuthorizedAsync(victim, HttpMethod.Get, "/api/v1/me", victimToken);
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
        var victimRefresh = await victim.PostAsync("/api/v1/auth/refresh", null);
        Assert.Equal(HttpStatusCode.Unauthorized, victimRefresh.StatusCode);
    }

    [Fact]
    public async Task Two_refreshes_at_the_same_moment_give_one_winner_and_keep_the_session()
    {
        var client = factory.CreateHttpsClient();
        var email = NewEmail();
        await RegisterAsync(client, email);
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, Password));
        var cookie = RefreshCookieOf(login);

        // what React StrictMode or two parallel 401s would do
        var results = await Task.WhenAll(
            RefreshWithCookieAsync(factory.CreateHttpsClient(), cookie),
            RefreshWithCookieAsync(factory.CreateHttpsClient(), cookie));

        var winners = results.Where(r => r.StatusCode == HttpStatusCode.OK).ToList();
        Assert.Single(winners);
        Assert.Single(results, r => r.StatusCode == HttpStatusCode.Unauthorized);

        var token = (await winners[0].Content.ReadFromJsonAsync<LoginResponse>())!.AccessToken!;
        var me = await SendAuthorizedAsync(client, HttpMethod.Get, "/api/v1/me", token);
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
    }

    [Fact]
    public async Task Me_without_token_returns_401()
    {
        var client = factory.CreateHttpsClient();
        var response = await client.GetAsync("/api/v1/me");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Forgot_password_answers_the_same_for_unknown_email()
    {
        var client = factory.CreateHttpsClient();
        var email = NewEmail();
        await RegisterAsync(client, email);

        var known = await client.PostAsJsonAsync("/api/v1/auth/forgot-password", new ForgotPasswordRequest(email));
        var unknown = await client.PostAsJsonAsync("/api/v1/auth/forgot-password", new ForgotPasswordRequest(NewEmail()));

        Assert.Equal(HttpStatusCode.Accepted, known.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, unknown.StatusCode);
        Assert.Equal(await known.Content.ReadAsStringAsync(), await unknown.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Reset_password_changes_it_and_signs_out_every_device()
    {
        var client = factory.CreateHttpsClient();
        var email = NewEmail();
        await RegisterAsync(client, email);
        var oldToken = await LoginForTokenAsync(client, email, Password);

        await client.PostAsJsonAsync("/api/v1/auth/forgot-password", new ForgotPasswordRequest(email));
        var (userId, resetToken) = ResetLinkSentTo(email);

        const string newPassword = "N3w!Passw0rd-x";
        var reset = await client.PostAsJsonAsync("/api/v1/auth/reset-password",
            new ResetPasswordRequest(userId, resetToken, newPassword));
        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);

        var oldSession = await SendAuthorizedAsync(client, HttpMethod.Get, "/api/v1/me", oldToken);
        Assert.Equal(HttpStatusCode.Unauthorized, oldSession.StatusCode);

        var oldPassword = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, Password));
        Assert.Equal(HttpStatusCode.Unauthorized, oldPassword.StatusCode);

        await LoginForTokenAsync(client, email, newPassword);

        // the same link can't be used twice
        var again = await client.PostAsJsonAsync("/api/v1/auth/reset-password",
            new ResetPasswordRequest(userId, resetToken, "An0ther!Passw0rd"));
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
    }

    [Fact]
    public async Task Login_with_mfa_needs_the_authenticator_code()
    {
        var client = factory.CreateHttpsClient();
        var email = NewEmail();
        await RegisterAsync(client, email);
        var authenticatorKey = await EnableMfaAsync(email);

        var first = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, Password));
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var step = await first.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.True(step!.MfaRequired);
        Assert.Null(step.AccessToken);
        Assert.False(first.Headers.Contains("Set-Cookie"));

        var wrong = await client.PostAsJsonAsync("/api/v1/auth/login/mfa", new LoginMfaRequest(step.MfaToken!, "000000", null));
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);

        var code = Totp.Compute(authenticatorKey, DateTimeOffset.UtcNow);
        var right = await client.PostAsJsonAsync("/api/v1/auth/login/mfa", new LoginMfaRequest(step.MfaToken!, code, null));
        Assert.Equal(HttpStatusCode.OK, right.StatusCode);

        var signedIn = await right.Content.ReadFromJsonAsync<LoginResponse>();
        var me = await GetMeAsync(client, signedIn!.AccessToken!);
        Assert.True(me.MfaEnabled);
    }

    [Fact]
    public async Task Tampered_mfa_token_is_rejected()
    {
        var client = factory.CreateHttpsClient();
        var response = await client.PostAsJsonAsync("/api/v1/auth/login/mfa", new LoginMfaRequest("not-a-real-ticket", "123456", null));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ---- helpers ----

    private static string NewEmail() => $"user-{Guid.NewGuid():N}@test.local";

    private static async Task<HttpResponseMessage> RegisterAsync(HttpClient client, string email)
    {
        var legal = await client.GetFromJsonAsync<LegalVersionResponse>("/api/v1/legal/current");
        return await client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequest("Test User", email, Password, "Acme Security", legal!.Version));
    }

    private static async Task<string> LoginForTokenAsync(HttpClient client, string email, string password)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, password));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.False(body!.MfaRequired);
        return body.AccessToken!;
    }

    private static async Task<MeResponse> GetMeAsync(HttpClient client, string token)
    {
        var response = await SendAuthorizedAsync(client, HttpMethod.Get, "/api/v1/me", token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<MeResponse>())!;
    }

    private static Task<HttpResponseMessage> SendAuthorizedAsync(HttpClient client, HttpMethod method, string url, string token)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client.SendAsync(request);
    }

    private static Task<HttpResponseMessage> RefreshWithCookieAsync(HttpClient client, string refreshToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
        request.Headers.Add("Cookie", $"dnc_refresh={refreshToken}");
        return client.SendAsync(request);
    }

    private static string RefreshCookieOf(HttpResponseMessage response)
    {
        var header = response.Headers.GetValues("Set-Cookie").Single(h => h.StartsWith("dnc_refresh="));
        Assert.Contains("httponly", header, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", header, StringComparison.OrdinalIgnoreCase);
        return header.Split(';')[0]["dnc_refresh=".Length..];
    }

    private static async Task<string?> TitleOf(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString();

    private (Guid UserId, string Token) ResetLinkSentTo(string email)
    {
        var mail = factory.Emails.Sent.Last(m => m.To == email);
        var match = Regex.Match(mail.Body, "uid=([0-9a-fA-F-]+)&amp;token=([^\"]+)|uid=([0-9a-fA-F-]+)&token=([^\"]+)");
        Assert.True(match.Success, "reset link not found in the email");
        var uid = match.Groups[1].Success ? match.Groups[1].Value : match.Groups[3].Value;
        var token = match.Groups[2].Success ? match.Groups[2].Value : match.Groups[4].Value;
        return (Guid.Parse(uid), Uri.UnescapeDataString(token));
    }

    private async Task<string> EnableMfaAsync(string email)
    {
        // The enrollment endpoints come later (Phase 8), so the test turns MFA on directly.
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = (await users.FindByEmailAsync(email))!;
        await users.ResetAuthenticatorKeyAsync(user);
        await users.SetTwoFactorEnabledAsync(user, true);
        return (await users.GetAuthenticatorKeyAsync(user))!;
    }
}

/// <summary>What an authenticator app does: RFC 6238, SHA-1, 30-second steps, 6 digits.</summary>
internal static class Totp
{
    public static string Compute(string base32Key, DateTimeOffset now)
    {
        var key = FromBase32(base32Key);
        var counter = now.ToUnixTimeSeconds() / 30;
        var counterBytes = BitConverter.GetBytes(counter);
        if (BitConverter.IsLittleEndian)
        {
            Array.Reverse(counterBytes);
        }

        var hash = HMACSHA1.HashData(key, counterBytes);
        var offset = hash[^1] & 0x0F;
        var binary = ((hash[offset] & 0x7F) << 24) | (hash[offset + 1] << 16) | (hash[offset + 2] << 8) | hash[offset + 3];
        return (binary % 1_000_000).ToString("D6");
    }

    private static byte[] FromBase32(string input)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        input = input.TrimEnd('=').ToUpperInvariant();
        var output = new List<byte>();
        int buffer = 0, bits = 0;
        foreach (var c in input)
        {
            buffer = (buffer << 5) | alphabet.IndexOf(c);
            bits += 5;
            if (bits >= 8)
            {
                bits -= 8;
                output.Add((byte)(buffer >> bits));
                buffer &= (1 << bits) - 1;
            }
        }
        return output.ToArray();
    }
}
