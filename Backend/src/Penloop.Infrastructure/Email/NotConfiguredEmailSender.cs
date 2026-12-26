using Penloop.Infrastructure.Common;

namespace Penloop.Infrastructure.Email;

/// <summary>
/// Used outside Development while Smtp:Host is not set (the provider is still TBD).
/// It fails instead of writing the message to the log, because a reset link
/// in a server log is a way into someone's account.
/// </summary>
public sealed class NotConfiguredEmailSender : IEmailSender
{
    public Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct) =>
        throw new InvalidOperationException("No email provider is configured: set Smtp:Host.");
}
