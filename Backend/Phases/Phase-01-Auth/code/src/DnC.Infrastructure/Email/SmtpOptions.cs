using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace DnC.Infrastructure.Email;

public enum SmtpSecurity
{
    /// <summary>Port 587: starts plain and must switch to TLS before anything is sent.</summary>
    StartTls,

    /// <summary>Port 465: TLS from the first byte.</summary>
    Tls,

    /// <summary>No encryption. Allowed only for a mail catcher on this machine.</summary>
    None
}

/// <summary>
/// Any provider that offers SMTP works, so choosing one is configuration, not code.
/// Without a Host, no email is sent (see DependencyInjection).
/// </summary>
public sealed class SmtpOptions
{
    public const string Section = "Smtp";

    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public SmtpSecurity Security { get; set; } = SmtpSecurity.StartTls;

    /// <summary>The password belongs in an environment variable (Smtp__Password) or user-secrets.</summary>
    public string? UserName { get; set; }
    public string? Password { get; set; }

    public string FromAddress { get; set; } = "";
    public string FromName { get; set; } = "Divide And Conquer";

    public static bool IsConfigured(IConfiguration configuration) => !string.IsNullOrWhiteSpace(configuration[$"{Section}:Host"]);

    public string? Problem()
    {
        if (Port is < 1 or > 65535)
        {
            return "Smtp:Port must be between 1 and 65535.";
        }
        if (!MimeKit.MailboxAddress.TryParse(FromAddress, out _))
        {
            return "Smtp:FromAddress must be an email address.";
        }
        if (string.IsNullOrEmpty(UserName) != string.IsNullOrEmpty(Password))
        {
            return "Set both Smtp:UserName and Smtp:Password, or neither.";
        }
        if (Security == SmtpSecurity.None && Host is not ("localhost" or "127.0.0.1" or "::1"))
        {
            // these emails carry password reset links
            return "Smtp:Security can be None only for a mail server on this machine.";
        }
        return null;
    }
}

/// <summary>Stops the server from starting with mail settings that can't work.</summary>
public sealed class SmtpOptionsCheck : IValidateOptions<SmtpOptions>
{
    public ValidateOptionsResult Validate(string? name, SmtpOptions options) =>
        options.Problem() is { } problem ? ValidateOptionsResult.Fail(problem) : ValidateOptionsResult.Success;
}
