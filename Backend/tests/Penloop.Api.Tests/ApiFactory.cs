using System.Collections.Concurrent;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Penloop.Api.Features.Websites;
using Penloop.Infrastructure.Common;
using Penloop.Infrastructure.Persistence;

namespace Penloop.Api.Tests;

/// <summary>
/// Runs the real API in memory against a separate database, PenLoop_Tests,
/// on the same SQL Server container. Every test uses fresh emails, so the database is never wiped.
/// Two runs at the same time take scans from each other's queue: give one of them another database
/// name in the DNC_TEST_DATABASE environment variable.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly string _connectionString;

    public ApiFactory()
    {
        // Same place the API reads it from locally: user-secrets, or an environment variable in CI.
        var config = new ConfigurationBuilder()
            .AddUserSecrets<Program>(optional: true)
            .AddEnvironmentVariables()
            .Build();

        var main = config.GetConnectionString("Default")
            ?? throw new InvalidOperationException("ConnectionStrings:Default is not set for the tests.");

        _connectionString = new SqlConnectionStringBuilder(main) { InitialCatalog = config["DNC_TEST_DATABASE"] ?? "PenLoop_Tests" }.ConnectionString;
    }

    public CapturingEmailSender Emails { get; } = new();

    /// <summary>DNS answers the tests control, so verification never depends on the real internet.</summary>
    public FakeDns Dns { get; } = new();

    /// <summary>Makes the next save of a scan hit a concurrency conflict, as if a worker saved it first.</summary>
    public ConflictInjector Conflicts { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Default", _connectionString);
        builder.UseSetting("Jwt:SigningKey", "test-signing-key-test-signing-key-0123456789");
        builder.UseSetting("RateLimiting:AuthPermitPerMinute", "100000");
        builder.UseSetting("RateLimiting:DomainChecksPerMinute", "100000");
        builder.UseSetting("Jobs:UseHangfire", "false");

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IEmailSender>(Emails);
            services.AddSingleton<IDnsTxtLookup>(Dns);
            services.AddSingleton(Conflicts);
            services.ConfigureDbContext<AppDbContext>((sp, options) => options.AddInterceptors(sp.GetRequiredService<ConflictInjector>()));
        });
    }

    public HttpClient CreateHttpsClient() =>
        // https, so the Secure refresh cookie is kept and sent back like a browser would
        CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    public async Task InitializeAsync()
    {
        // The API seeds data on start, so the schema has to exist before the server is built.
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(_connectionString).Options;
        await using var db = new AppDbContext(options);
        await db.Database.MigrateAsync();
    }

    Task IAsyncLifetime.DisposeAsync() => Task.CompletedTask;
}

public sealed class CapturingEmailSender : IEmailSender
{
    public ConcurrentQueue<(string To, string Subject, string Body)> Sent { get; } = new();

    public Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct)
    {
        Sent.Enqueue((to, subject, htmlBody));
        return Task.CompletedTask;
    }
}

public sealed class FakeDns : IDnsTxtLookup
{
    private readonly ConcurrentDictionary<string, string[]> _records = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, bool> _broken = new(StringComparer.OrdinalIgnoreCase);

    public void SetTxt(string name, params string[] values) => _records[name] = values;

    public void Break(string name) => _broken[name] = true;

    private readonly ConcurrentDictionary<string, Func<Task>> _duringLookup = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Runs once, while the lookup for this name is "in flight": lets a test change things mid-check.</summary>
    public void DuringLookup(string name, Func<Task> action) => _duringLookup[name] = action;

    public async Task<IReadOnlyList<string>> GetTxtRecordsAsync(string name, CancellationToken ct)
    {
        if (_duringLookup.TryRemove(name, out var action))
        {
            await action();
        }
        if (_broken.ContainsKey(name))
        {
            throw new DnsLookupException("simulated DNS failure");
        }
        return _records.TryGetValue(name, out var values) ? values : [];
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "api";
}
