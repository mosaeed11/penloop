using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using DnC.Application.Workers;
using DnC.Domain.Workers;
using DnC.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace DnC.Infrastructure.Workers;

public static class WorkerKeys
{
    public const string Scheme = "WorkerApiKey";
    public const string Header = "X-Worker-Key";
    public const string Role = "Worker";
    private const string KeyPrefix = "dncw_";

    /// <summary>A new random key. Returned to the admin once; only its hash is stored.</summary>
    public static string NewKey() => KeyPrefix + Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));

    public static string Hash(string key) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)));

    public static string Prefix(string key) => key[..Math.Min(12, key.Length)];
}

/// <summary>Creates workers and rotates their keys.</summary>
public sealed class WorkerRegistry(AppDbContext db, TimeProvider clock)
{
    public async Task<(Worker Worker, string ApiKey)> RegisterAsync(string name, CancellationToken ct)
    {
        var key = WorkerKeys.NewKey();
        var worker = Worker.Register(name, WorkerKeys.Hash(key), WorkerKeys.Prefix(key), clock.GetUtcNow());
        db.Workers.Add(worker);
        await db.SaveChangesAsync(ct);
        return (worker, key);
    }

    public string RotateKey(Worker worker)
    {
        var key = WorkerKeys.NewKey();
        worker.RotateKey(WorkerKeys.Hash(key), WorkerKeys.Prefix(key));
        return key;
    }
}

/// <summary>
/// Authenticates workers on /internal/* by the key in the X-Worker-Key header. A disabled worker's key
/// stops working at once. Workers get only the "Worker" role, which no user endpoint accepts.
/// </summary>
public sealed class WorkerKeyHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    AppDbContext db,
    WorkerContext workerContext)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(WorkerKeys.Header, out var values) || values.Count != 1 || string.IsNullOrWhiteSpace(values[0]))
        {
            return AuthenticateResult.NoResult();
        }

        var hash = WorkerKeys.Hash(values[0]!);
        var worker = await db.Workers.AsNoTracking()
            .Where(w => w.ApiKeyHash == hash)
            .Select(w => new { w.Id, w.DisabledAt })
            .FirstOrDefaultAsync(Context.RequestAborted);

        if (worker is null)
        {
            return AuthenticateResult.Fail("Unknown worker key.");
        }
        if (worker.DisabledAt is not null)
        {
            return AuthenticateResult.Fail("Worker is disabled.");
        }

        workerContext.Set(worker.Id);
        var identity = new ClaimsIdentity(
            [new Claim("sub", worker.Id.ToString()), new Claim("role", WorkerKeys.Role)],
            WorkerKeys.Scheme, "sub", "role");
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), WorkerKeys.Scheme));
    }
}
