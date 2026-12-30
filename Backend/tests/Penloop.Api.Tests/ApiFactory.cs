using System.Collections.Concurrent;
using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MySqlConnector;
using Penloop.Infrastructure.Email;
using Penloop.Infrastructure.Persistence;
using Penloop.Infrastructure.Services;
using Testcontainers.MySql;

namespace Penloop.Api.Tests;

/// <summary>
/// The real API on a real MySQL 8.4 in Docker, with the tables of Database/schema.sql.
/// Only the outside world is replaced: DNS, the mail server and the websites that get scanned.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly MySqlContainer _mysql = new MySqlBuilder("mysql:8.4").WithDatabase("penloop_db").WithUsername("root").WithPassword("test-only")
        .WithTmpfsMount("/var/lib/mysql") // in memory: starts much faster
        .Build();

    public FakeDns Dns { get; } = new();

    public FakeMail Mail { get; } = new();

    public FakeWeb Web { get; } = new();

    public async Task InitializeAsync()
    {
        await _mysql.StartAsync();
        await using var connection = new MySqlConnection(_mysql.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new MySqlCommand(await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "schema.sql")), connection);
        await command.ExecuteNonQueryAsync();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _mysql.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:DefaultConnection", _mysql.GetConnectionString());
        builder.UseSetting("Jwt:SecretKey", "only-for-tests-only-for-tests-only-for-tests");
        builder.UseSetting("Encryption:Key", Convert.ToBase64String(new byte[32]));
        builder.UseSetting("RateLimiting:AuthPerMinute", "100000");
        builder.UseSetting("RateLimiting:DnsPerMinute", "100000");
        builder.UseSetting("RateLimiting:InvitationsPerMinute", "100000");
        builder.UseSetting("ScanWorker:Enabled", "false");
        builder.ConfigureTestServices(services =>
        {
            services.Replace(ServiceDescriptor.Singleton<IDnsTxtLookup>(Dns));
            services.Replace(ServiceDescriptor.Singleton<IEmailSender>(Mail));
            services.AddHttpClient(WebScanEngine.HttpClientName, http => http.Timeout = TimeSpan.FromSeconds(4)).ConfigurePrimaryHttpMessageHandler(() => Web);
        });
    }

    public async Task<T> InScopeAsync<T>(Func<IServiceProvider, Task<T>> action)
    {
        await using var scope = Services.CreateAsyncScope();
        return await action(scope.ServiceProvider);
    }

    public Task<T> DbAsync<T>(Func<PenloopDbContext, Task<T>> action) =>
        InScopeAsync(services => action(services.GetRequiredService<PenloopDbContext>()));

    /// <summary>What the background worker does, until the queue is empty.</summary>
    public async Task RunScansAsync()
    {
        while (await InScopeAsync(services => services.GetRequiredService<ScanProcessor>().RunNextAsync(CancellationToken.None)))
        {
        }
    }
}

[CollectionDefinition("api")]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>;

public sealed class FakeDns : IDnsTxtLookup
{
    public ConcurrentDictionary<string, string> Records { get; } = new();

    public bool Down { get; set; }

    public Task<IReadOnlyList<string>?> GetTxtAsync(string host, CancellationToken ct) => Task.FromResult<IReadOnlyList<string>?>(
        Down ? null : Records.TryGetValue(host, out var value) ? [value] : []);
}

public sealed class FakeMail : IEmailSender
{
    private readonly ConcurrentQueue<EmailMessage> _sent = new();

    public void Send(EmailMessage message) => _sent.Enqueue(message);

    public List<EmailMessage> To(string address) => _sent.Where(m => m.To == address).ToList();

    /// <summary>The token in the link of the last email to this address.</summary>
    public string Token(string address) => To(address)[^1].Text.Split("#token=")[1].Split('\n')[0].Trim();
}

/// <summary>Plays the scanned websites and remembers every request it got.</summary>
public sealed class FakeWeb : HttpMessageHandler
{
    public ConcurrentDictionary<string, Func<HttpRequestMessage, HttpResponseMessage>> Sites { get; } = new();

    public ConcurrentQueue<Uri> Requests { get; } = new();

    public IEnumerable<string> PathsOf(string host) => Requests.Where(u => u.Host == host).Select(u => u.AbsolutePath);

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        Requests.Enqueue(request.RequestUri!);
        return Sites.TryGetValue(request.RequestUri!.Host, out var site)
            ? Task.FromResult(site(request))
            : throw new HttpRequestException("No such host.");
    }

    protected override void Dispose(bool disposing)
    {
        // shared by all tests, so the client factory must not dispose it
    }

    public static HttpResponseMessage Html(string body, params (string Name, string Value)[] headers)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, System.Text.Encoding.UTF8, "text/html") };
        foreach (var (name, value) in headers)
        {
            response.Headers.TryAddWithoutValidation(name, value);
        }
        return response;
    }

    /// <summary>Sends the headers at once and the page never.</summary>
    public static HttpResponseMessage Stuck() => new(HttpStatusCode.OK) { Content = new StreamContent(new StuckStream()) };

    private sealed class StuckStream : MemoryStream
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
        {
            await Task.Delay(TimeSpan.FromSeconds(30), ct);
            return 0;
        }
    }

    public static readonly (string, string)[] SafeHeaders =
    [
        ("Strict-Transport-Security", "max-age=31536000"),
        ("Content-Security-Policy", "default-src 'self'; frame-ancestors 'self'"),
        ("X-Content-Type-Options", "nosniff")
    ];

    /// <summary>A site with every header in place that sends http:// to https://.</summary>
    public static HttpResponseMessage Safe(HttpRequestMessage request) => request.RequestUri! switch
    {
        { Scheme: "http" } => new HttpResponseMessage(HttpStatusCode.MovedPermanently),
        { AbsolutePath: "/" } => Html("<h1>Home</h1>", SafeHeaders),
        _ => new HttpResponseMessage(HttpStatusCode.NotFound)
    };
}
