using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Penloop.Api.Features.Auth;
using Penloop.Infrastructure.Identity;

namespace Penloop.Api.Tests;

/// <summary>Same JSON rules as the API: camelCase properties, snake_case enum strings.</summary>
public static class TestJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) }
    };

    public static async Task<T> ReadAsync<T>(this HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync();
            throw new Xunit.Sdk.XunitException($"Expected success but got {(int)response.StatusCode}: {body}");
        }
        return (await response.Content.ReadFromJsonAsync<T>(Options))!;
    }

    public static Task<HttpResponseMessage> PostJsonAsync<T>(this HttpClient client, string url, T body) =>
        client.PostAsJsonAsync(url, body, Options);

    public static Task<HttpResponseMessage> PutJsonAsync<T>(this HttpClient client, string url, T body) =>
        client.PutAsJsonAsync(url, body, Options);

    public static Task<HttpResponseMessage> PatchJsonAsync<T>(this HttpClient client, string url, T body) =>
        client.PatchAsJsonAsync(url, body, Options);

    public static async Task<string?> ProblemCodeAsync(this HttpResponseMessage response)
    {
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        return json.TryGetProperty("code", out var code) ? code.GetString() : null;
    }
}

/// <summary>A signed-in user and an HttpClient that sends their access token.</summary>
public sealed record SignedInUser(HttpClient Client, Guid UserId, string Email, string Password, Guid? OrgId);

public static class Accounts
{
    public const string Password = "Str0ng!Passw0rd";

    public static string NewEmail() => $"user-{Guid.NewGuid():N}@example.test";

    /// <summary>Registers a client (who owns a new organization) and signs in.</summary>
    public static async Task<SignedInUser> NewClientAsync(this ApiFactory factory, string organization = "Acme Security")
    {
        var client = factory.CreateHttpsClient();
        var email = NewEmail();
        var legal = await client.GetFromJsonAsync<LegalVersionResponse>("/api/v1/legal/current");
        var registered = await client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequest("Test User", email, Password, organization, legal!.Version));
        var ids = await registered.ReadAsync<RegisterResponse>();

        await SignInAsync(client, email, Password);
        return new SignedInUser(client, ids.UserId, email, Password, ids.OrganizationId);
    }

    /// <summary>A user with a platform role (admin or expert). They also own an organization, which is ignored.</summary>
    public static async Task<SignedInUser> NewPlatformUserAsync(this ApiFactory factory, string role)
    {
        var user = await factory.NewClientAsync("Platform staff");
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var entity = (await users.FindByIdAsync(user.UserId.ToString()))!;
            await users.AddToRoleAsync(entity, role);
        }

        // sign in again so the new role is in the token
        await SignInAsync(user.Client, user.Email, user.Password);
        return user;
    }

    public static async Task SignInAsync(HttpClient client, string email, string password)
    {
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, password));
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var body = await login.Content.ReadFromJsonAsync<LoginResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body!.AccessToken);
    }
}
