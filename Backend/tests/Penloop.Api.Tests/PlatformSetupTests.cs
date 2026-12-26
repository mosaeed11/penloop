using System.Text.RegularExpressions;
using System.Transactions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Penloop.Api.Features.Admin;
using Penloop.Api.Features.Auth;
using Penloop.Domain.Accounts;
using Penloop.Infrastructure.Identity;
using Penloop.Infrastructure.Persistence;

namespace Penloop.Api.Tests;

/// <summary>
/// Everything here happens inside a transaction that is never completed. The test database is shared and
/// already has admins, so "no admin yet" can only be shown by hiding them until the rollback.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class PlatformSetupTests(ApiFactory factory)
{
    private static TransactionScope RolledBack() => new(
        TransactionScopeOption.Required,
        new TransactionOptions { IsolationLevel = IsolationLevel.ReadCommitted, Timeout = TimeSpan.FromMinutes(1) },
        TransactionScopeAsyncFlowOption.Enabled);

    private async Task<(int ExitCode, string Output)> RunAsync(params string[] args)
    {
        var output = new StringWriter();
        var code = await SetupCommands.RunAsync(factory.Services, args, output);
        return (code, output.ToString());
    }

    private async Task HideAdminsAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var roleId = await db.Roles.Where(r => r.Name == ApplicationRole.PlatformAdmin).Select(r => r.Id).SingleAsync();
        await db.UserRoles.Where(r => r.RoleId == roleId).ExecuteDeleteAsync();
    }

    [Fact]
    public async Task First_admin_is_created_without_a_password_and_sets_one_from_the_link()
    {
        using var rollback = RolledBack();
        await HideAdminsAsync();
        var email = $"admin-{Guid.NewGuid():N}@example.com";

        var created = await RunAsync("setup", "create-admin", "--email", email, "--name", "First Admin");
        Assert.True(created.ExitCode == 0, created.Output);

        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var admin = (await users.FindByEmailAsync(email))!;
            Assert.Null(admin.PasswordHash);
            Assert.True(await users.IsInRoleAsync(admin, ApplicationRole.PlatformAdmin));
            Assert.True(await scope.ServiceProvider.GetRequiredService<AppDbContext>().AuditLogs
                .AnyAsync(l => l.Action == "platform.first_admin_created" && l.TargetId == admin.Id));
        }

        // a second link works while there is still no password
        var renewed = await RunAsync("setup", "admin-link", "--email", email);
        Assert.Equal(0, renewed.ExitCode);

        var link = Regex.Match(renewed.Output, @"\?uid=(?<uid>[^&\s]+)&token=(?<token>\S+)");
        using (var scope = factory.Services.CreateScope())
        {
            var auth = scope.ServiceProvider.GetRequiredService<IAuthService>();
            var reset = await auth.ResetPasswordAsync(
                new ResetPasswordRequest(Guid.Parse(link.Groups["uid"].Value), Uri.UnescapeDataString(link.Groups["token"].Value), "Str0ng-Passw0rd!"), default);
            Assert.True(reset.Succeeded);
        }

        // and both commands are closed from here on
        Assert.Equal(1, (await RunAsync("setup", "admin-link", "--email", email)).ExitCode);
        var second = await RunAsync("setup", "create-admin", "--email", $"x{email}", "--name", "Second");
        Assert.Equal(1, second.ExitCode);
        Assert.Contains("already exists", second.Output);
    }

    [Fact]
    public async Task An_address_that_already_registered_is_not_promoted_to_admin()
    {
        var client = await factory.NewClientAsync();
        using var rollback = RolledBack();
        await HideAdminsAsync();

        var result = await RunAsync("setup", "create-admin", "--email", client.Email, "--name", "Someone");

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("already has an account", result.Output);
    }

    [Fact]
    public async Task Publishing_a_terms_version_makes_it_current_and_the_same_version_is_refused()
    {
        using var rollback = RolledBack();
        var version = Guid.NewGuid().ToString("N")[..12];

        Assert.Equal(0, (await RunAsync("setup", "publish-legal", "--version", version)).ExitCode);
        Assert.Equal(1, (await RunAsync("setup", "publish-legal", "--version", version)).ExitCode);

        using var scope = factory.Services.CreateScope();
        var current = await scope.ServiceProvider.GetRequiredService<AppDbContext>().LegalVersions
            .OrderByDescending(v => v.PublishedAt).FirstAsync();
        Assert.Equal(version, current.Version);
    }

    [Fact]
    public async Task A_wrong_command_prints_the_usage_and_fails()
    {
        var result = await RunAsync("setup", "create-admin", "--email", "a@example.com");
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("publish-legal", result.Output);
    }

    [Fact]
    public async Task Cleanup_deletes_only_what_is_past_its_retention_and_nothing_by_default()
    {
        var client = await factory.NewClientAsync();
        var now = DateTimeOffset.UtcNow;
        var email = $"old-{Guid.NewGuid():N}@example.com";

        using var rollback = RolledBack();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var ended = UserSession.Start(client.UserId, Hash(), null, null, now.AddDays(-60), TimeSpan.FromDays(14));
        var live = UserSession.Start(client.UserId, Hash(), null, null, now.AddDays(-60), TimeSpan.FromDays(90));
        db.UserSessions.AddRange(ended, live);
        db.UsedRefreshTokens.AddRange(
            UsedRefreshToken.Record(ended.Id, Hash(), now.AddDays(-59)),
            UsedRefreshToken.Record(live.Id, Hash(), now.AddDays(-59)));
        db.LoginAttempts.AddRange(
            LoginAttempt.Record(email, null, false, now.AddDays(-40)),
            LoginAttempt.Record(email, null, false, now.AddDays(-5)));
        await db.SaveChangesAsync();

        Task Clean(RetentionOptions retention) => new SignInCleanup(
            db, Options.Create(retention), Options.Create(new LoginProtectionOptions()), TimeProvider.System, NullLogger<SignInCleanup>.Instance)
            .RunAsync(default);
        Task<int> Attempts() => db.LoginAttempts.CountAsync(a => a.Email == email);
        Task<List<Guid>> TokenSessions() => db.UsedRefreshTokens
            .Where(t => t.SessionId == ended.Id || t.SessionId == live.Id).Select(t => t.SessionId).ToListAsync();

        await Clean(new RetentionOptions());
        Assert.Equal(2, await Attempts());
        Assert.Equal(2, (await TokenSessions()).Count);

        await Clean(new RetentionOptions { LoginAttemptDays = 30, UsedRefreshTokenDays = 30 });
        Assert.Equal(1, await Attempts());
        // the token of the session that can still be refreshed stays, however old it is
        Assert.Equal(live.Id, Assert.Single(await TokenSessions()));
    }

    private static string Hash() => Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N");
}
