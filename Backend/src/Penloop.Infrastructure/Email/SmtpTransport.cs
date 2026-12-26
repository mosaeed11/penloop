using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Penloop.Infrastructure.Email;

public sealed class SmtpTransport(IOptions<SmtpOptions> options) : IEmailTransport
{
    private readonly SmtpOptions _options = options.Value;

    public async Task DeliverAsync(QueuedEmail email, CancellationToken ct)
    {
        using var message = new MimeMessage();
        message.From.Add(new MailboxAddress(_options.FromName, _options.FromAddress));
        message.To.Add(MailboxAddress.Parse(email.To));
        message.Subject = email.Subject;
        message.Body = new TextPart("html") { Text = email.HtmlBody };

        using var client = new SmtpClient { Timeout = 15_000 };
        await client.ConnectAsync(_options.Host, _options.Port, _options.Security switch
        {
            SmtpSecurity.StartTls => SecureSocketOptions.StartTls, // fails if the server has no TLS, never falls back to plain
            SmtpSecurity.Tls => SecureSocketOptions.SslOnConnect,
            _ => SecureSocketOptions.None
        }, ct);
        if (!string.IsNullOrEmpty(_options.UserName))
        {
            await client.AuthenticateAsync(_options.UserName, _options.Password!, ct);
        }
        await client.SendAsync(new SendRequest(message), ct);
        await client.DisconnectAsync(quit: true, ct);
    }
}
