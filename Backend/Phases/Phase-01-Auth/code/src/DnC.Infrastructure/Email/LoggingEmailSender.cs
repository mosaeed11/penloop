using DnC.Application.Common;
using Microsoft.Extensions.Logging;

namespace DnC.Infrastructure.Email;

/// <summary>
/// Development only, while Smtp:Host is not set (see DependencyInjection).
/// It writes the message to the log instead of sending it, so the reset link
/// shows up in the Visual Studio Output window.
/// </summary>
public sealed class LoggingEmailSender(ILogger<LoggingEmailSender> logger) : IEmailSender
{
    public Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct)
    {
        logger.LogWarning("Smtp:Host is not set. Email to {To}: {Subject}\n{Body}", to, subject, htmlBody);
        return Task.CompletedTask;
    }
}
