using System.Net;
using Hangfire;
using Hangfire.Storage;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Penloop.Infrastructure.Common;
using Penloop.Infrastructure.Email;

namespace Penloop.Api.Tests;

/// <summary>Starts the API the way a server would, instead of in Development.</summary>
[Collection(ApiCollection.Name)]
public sealed class ProductionTests(ApiFactory factory)
{
    private WebApplicationFactory<Program> Production(params (string Key, string Value)[] settings) => factory.WithWebHostBuilder(builder =>
    {
        builder.UseEnvironment("Production");
        foreach (var (key, value) in settings)
        {
            builder.UseSetting(key, value);
        }
    });

    private static readonly WebApplicationFactoryClientOptions Https = new() { BaseAddress = new Uri("https://api.example.test") };

    [Theory]
    [InlineData("http://localhost:5173")]
    [InlineData("https://localhost")]
    [InlineData("http://app.example.test")]
    public void Does_not_start_when_email_links_would_be_unusable_or_unencrypted(string baseUrl)
    {
        using var production = Production(("Frontend:BaseUrl", baseUrl));
        var error = Assert.Throws<OptionsValidationException>(() => production.CreateClient(Https));
        Assert.Contains("Frontend:BaseUrl", error.Message);
    }

    [Fact]
    public void Does_not_start_with_broken_mail_settings()
    {
        using var production = Production(
            ("Frontend:BaseUrl", "https://app.example.test"), ("Smtp:Host", "smtp.example.test"), ("Smtp:FromAddress", "a@example.test"), ("Smtp:Security", "None"));
        var error = Assert.Throws<OptionsValidationException>(() => production.CreateClient(Https));
        Assert.Contains("Smtp:Security", error.Message);
    }

    [Fact]
    public async Task Starts_with_real_settings_and_hides_the_development_pages()
    {
        using var production = Production(
            ("Frontend:BaseUrl", "https://app.example.test"), ("Smtp:Host", "smtp.example.test"), ("Smtp:FromAddress", "a@example.test"));
        var client = production.CreateClient(Https);

        var health = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.True(health.Headers.Contains("Strict-Transport-Security"));

        foreach (var page in new[] { "/scalar/v1", "/openapi/v1.json", "/hangfire" })
        {
            Assert.NotEqual(HttpStatusCode.OK, (await client.GetAsync(page)).StatusCode);
        }
        Assert.Contains(production.Services.GetServices<IEmailSender>(), sender => sender is EmailQueue);
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("smtp.example.test", false)]
    public void Says_at_startup_when_no_email_will_be_sent(string host, bool warns)
    {
        var log = new StartupLog();
        using var production = Production(
            ("Frontend:BaseUrl", "https://app.example.test"), ("Smtp:Host", host), ("Smtp:FromAddress", "a@example.test"))
            .WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(log)));
        production.CreateClient(Https);

        Assert.Equal(warns, log.Lines.Any(l => l.StartsWith("Warning: Smtp:Host is not set")));
    }

    private sealed class StartupLog : ILoggerProvider, ILogger
    {
        public System.Collections.Concurrent.ConcurrentQueue<string> Lines { get; } = new();
        public ILogger CreateLogger(string categoryName) => this;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Lines.Enqueue($"{logLevel}: {formatter(state, exception)}");
        public void Dispose() { }
    }

    [Fact]
    public async Task Background_jobs_are_registered_at_startup()
    {
        // every other test runs jobs inline, so only this one starts the real Hangfire
        using var production = Production(("Frontend:BaseUrl", "https://app.example.test"), ("Jobs:UseHangfire", "true"));
        Assert.Equal(HttpStatusCode.OK, (await production.CreateClient(Https).GetAsync("/health")).StatusCode);

        using var storage = production.Services.GetRequiredService<JobStorage>().GetConnection();
        Assert.Equal(["scan-maintenance", "scheduled-scans", "sign-in-cleanup"], storage.GetRecurringJobs().Select(j => j.Id).Order());
    }

    [Theory]
    [InlineData("/health", HttpStatusCode.OK)]
    [InlineData("/api/v1/me", HttpStatusCode.Unauthorized)]
    [InlineData("/api/v1/legal/no-such-page", HttpStatusCode.Unauthorized)] // unknown addresses ask for a token too
    public async Task Every_answer_has_the_security_headers(string path, HttpStatusCode expected)
    {
        var response = await factory.CreateHttpsClient().GetAsync(path);

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal("DENY", Assert.Single(response.Headers.GetValues("X-Frame-Options")));
        Assert.Equal("no-referrer", Assert.Single(response.Headers.GetValues("Referrer-Policy")));
        Assert.Contains("default-src 'none'", Assert.Single(response.Headers.GetValues("Content-Security-Policy")));
    }
}
