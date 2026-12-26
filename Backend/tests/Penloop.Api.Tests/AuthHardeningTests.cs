using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Penloop.Api.Features.Auth;
using Penloop.Domain.Accounts;
using Penloop.Infrastructure;
using Penloop.Infrastructure.Common;
using Penloop.Infrastructure.Email;
using Penloop.Infrastructure.Persistence;

namespace Penloop.Api.Tests;

[Collection(ApiCollection.Name)]
public sealed class AuthHardeningTests(ApiFactory factory)
{
    private const string Password = "Str0ng!Passw0rd";

    [Fact]
    public async Task Only_the_sign_in_endpoints_are_open_without_a_token()
    {
        // The fallback policy makes everything else need a signed-in user.
        // If this list grows, the new anonymous endpoint has to be a deliberate choice.
        var anonymous = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(e => e.RoutePattern.RawText!.TrimStart('/'))
            .Where(p => p.StartsWith("api", StringComparison.Ordinal))
            .Order()
            .ToArray();

        Assert.Equal(
            [
                "api/v1/auth/forgot-password", "api/v1/auth/login", "api/v1/auth/login/mfa", "api/v1/auth/refresh",
                "api/v1/auth/register", "api/v1/auth/reset-password", "api/v1/auth/verify-email",
                "api/v1/invitations/accept", "api/v1/invitations/preview", "api/v1/legal/current"
            ],
            anonymous);
    }

    [Fact]
    public async Task Same_email_registered_at_the_same_moment_gives_one_201_and_the_rest_409()
    {
        var email = NewEmail();
        var responses = await Task.WhenAll(
            Enumerable.Range(0, 6).Select(_ => RegisterAsync(factory.CreateHttpsClient(), email)));

        var codes = responses.Select(r => r.StatusCode).ToArray();
        Assert.Single(codes, HttpStatusCode.Created);
        Assert.All(codes.Where(c => c != HttpStatusCode.Created), c => Assert.Equal(HttpStatusCode.Conflict, c));
    }

    [Fact]
    public async Task Email_with_an_apostrophe_can_register()
    {
        var response = await RegisterAsync(factory.CreateHttpsClient(), $"o'brien-{Guid.NewGuid():N}@test.local");
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Weak_password_errors_stay_under_password_and_not_email()
    {
        var client = factory.CreateHttpsClient();
        var legal = await client.GetFromJsonAsync<LegalVersionResponse>("/api/v1/legal/current");
        var response = await client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequest("Test User", NewEmail(), "short", "Acme", legal!.Version));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.True(errors.TryGetProperty("password", out _));
        Assert.False(errors.TryGetProperty("email", out _));
    }

    [Fact]
    public async Task Failures_spread_over_many_ips_block_the_email()
    {
        var client = factory.CreateHttpsClient();
        var email = NewEmail();
        await RegisterAsync(client, email);

        // 20 failures, each from a different IP, so no single email+IP pair reaches 5.
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var now = DateTimeOffset.UtcNow;
            for (var i = 0; i < 20; i++)
            {
                db.LoginAttempts.Add(LoginAttempt.Record(email, $"203.0.113.{i + 1}", succeeded: false, now));
            }
            await db.SaveChangesAsync();
        }

        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, Password));
        Assert.Equal(HttpStatusCode.TooManyRequests, login.StatusCode);
    }

    [Fact]
    public async Task Refresh_cookie_is_scoped_to_the_refresh_endpoint()
    {
        var client = factory.CreateHttpsClient();
        var email = NewEmail();
        await RegisterAsync(client, email);

        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, Password));
        var cookie = login.Headers.GetValues("Set-Cookie").Single(h => h.StartsWith("dnc_refresh="));

        Assert.Contains("path=/api/v1/auth/refresh", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("Development", typeof(LoggingEmailSender))]
    [InlineData("Production", typeof(NotConfiguredEmailSender))]
    [InlineData("Staging", typeof(NotConfiguredEmailSender))]
    public void Emails_go_to_the_log_only_in_development(string environmentName, Type expected)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = "Server=unused;Database=unused",
                ["Jwt:SigningKey"] = "test-signing-key-test-signing-key-0123456789"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(config, new FakeEnvironment(environmentName));

        using var provider = services.BuildServiceProvider();
        Assert.IsType(expected, provider.GetRequiredService<IEmailSender>());
    }

    [Fact]
    public async Task Not_configured_email_sender_fails_instead_of_logging_the_link()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new NotConfiguredEmailSender().SendAsync("a@b.c", "Reset", "<a href='secret'>", CancellationToken.None));
    }

    private static string NewEmail() => $"user-{Guid.NewGuid():N}@test.local";

    private static async Task<HttpResponseMessage> RegisterAsync(HttpClient client, string email)
    {
        var legal = await client.GetFromJsonAsync<LegalVersionResponse>("/api/v1/legal/current");
        return await client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequest("Test User", email, Password, "Acme Security", legal!.Version));
    }

    private sealed class FakeEnvironment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "Penloop.Api";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
