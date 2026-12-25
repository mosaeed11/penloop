using DnC.Application.Common;
using DnC.Infrastructure.Setup;

namespace DnC.Api.Common;

/// <summary>
/// One-off commands for a new server. They run instead of the web server and then exit:
/// <code>
/// dotnet DnC.Api.dll setup publish-legal --version 1.0
/// dotnet DnC.Api.dll setup create-admin --email someone@example.com --name "Full Name"
/// dotnet DnC.Api.dll setup admin-link --email someone@example.com
/// </code>
/// </summary>
public static class SetupCommands
{
    public static bool IsSetup(string[] args) => args is ["setup", ..];

    /// <summary>Exit code 0 when it worked, 1 when it was refused or the command is wrong.</summary>
    public static async Task<int> RunAsync(IServiceProvider services, string[] args, TextWriter output, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var setup = scope.ServiceProvider.GetRequiredService<PlatformSetup>();

        switch (args)
        {
            case ["setup", "publish-legal", "--version", var version]:
                return Print(await setup.PublishLegalAsync(version, ct), v => $"Published terms version {v}.", output);

            case ["setup", "create-admin", "--email", var email, "--name", var name]:
                return Print(await setup.CreateFirstAdminAsync(email, name, ct), LinkMessage, output);

            case ["setup", "admin-link", "--email", var email]:
                return Print(await setup.NewFirstAdminLinkAsync(email, ct), LinkMessage, output);

            default:
                output.WriteLine("Commands:");
                output.WriteLine("  setup publish-legal --version <version>");
                output.WriteLine("  setup create-admin --email <email> --name <full name>");
                output.WriteLine("  setup admin-link --email <email>");
                return 1;
        }
    }

    private static string LinkMessage(string link) =>
        $"Open this link within 30 minutes to choose the admin's password. Don't share it:{Environment.NewLine}{link}";

    private static int Print(Result<string> result, Func<string, string> message, TextWriter output)
    {
        if (result.Error is { } error)
        {
            output.WriteLine($"Refused: {error.Message}");
            return 1;
        }
        output.WriteLine(message(result.Value!));
        return 0;
    }
}
