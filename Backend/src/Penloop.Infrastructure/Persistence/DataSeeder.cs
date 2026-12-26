using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Penloop.Domain.Accounts;
using Penloop.Domain.Methodology;
using Penloop.Infrastructure.Identity;

namespace Penloop.Infrastructure.Persistence;

public static class DataSeeder
{
    /// <summary>
    /// Fixed data the app cannot run without. Safe to run on every start: it only adds what is missing.
    /// It does not apply migrations; run "dotnet ef database update" for that.
    /// </summary>
    public static async Task SeedAsync(IServiceProvider services, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var roles = sp.GetRequiredService<RoleManager<ApplicationRole>>();
        var db = sp.GetRequiredService<AppDbContext>();
        var env = sp.GetRequiredService<IHostEnvironment>();
        var logger = sp.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DataSeeder));

        foreach (var name in new[] { ApplicationRole.PlatformAdmin, ApplicationRole.Expert })
        {
            if (!await roles.RoleExistsAsync(name))
            {
                await roles.CreateAsync(new ApplicationRole(name));
                logger.LogInformation("Created role {Role}", name);
            }
        }

        // Registration needs a published terms version. The real version name and text are TBD
        // with the team, so only local development gets a placeholder.
        if (env.IsDevelopment() && !await db.LegalVersions.AnyAsync(ct))
        {
            db.LegalVersions.Add(LegalVersion.Publish("dev-1", DateTimeOffset.UtcNow));
            await db.SaveChangesAsync(ct);
            logger.LogInformation("Published placeholder legal version dev-1 (development only)");
        }

        // Scans need a released methodology. The team's real test list is TBD, so development gets a
        // small placeholder version that says so in its changelog. Production starts empty and the
        // admin builds the first version in the methodology screen.
        if (env.IsDevelopment() && !await db.MethodologyVersions.AnyAsync(ct))
        {
            var now = DateTimeOffset.UtcNow;
            var version = MethodologyVersion.Draft("0.1-dev", "Placeholder for local development. Replace with the team's methodology.", null, now);
            MethodologyTest[] tests =
            [
                MethodologyTest.Define(version, "DNC-REC-001", "Subdomain and service discovery", "Reconnaissance", "A05:2025", null, "List of hosts and open services", false),
                MethodologyTest.Define(version, "DNC-CFG-001", "Security headers", "Configuration", "A02:2025", "Any HTTP response", "Response headers of the tested page", false),
                MethodologyTest.Define(version, "DNC-TLS-001", "TLS configuration", "Configuration", "A04:2025", "HTTPS endpoints", "Protocols and ciphers offered", false),
                MethodologyTest.Define(version, "DNC-INJ-001", "SQL injection in parameters", "Injection", "A05:2025", "Endpoints that take parameters", "Request, response and payload", true),
                MethodologyTest.Define(version, "DNC-XSS-001", "Reflected cross-site scripting", "Injection", "A05:2025", "Parameters echoed in the page", "Request, response and payload", true),
                MethodologyTest.Define(version, "DNC-AUTH-001", "Login brute-force protection", "Authentication", "A07:2025", "Only if a login form is found", "Attempts made and responses", true)
            ];
            version.Release(tests.Length, now);
            db.MethodologyVersions.Add(version);
            db.MethodologyTests.AddRange(tests);
            await db.SaveChangesAsync(ct);
            logger.LogInformation("Released placeholder methodology 0.1-dev (development only)");
        }
    }
}
