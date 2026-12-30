using System.Threading.Channels;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Penloop.Infrastructure.Email;

public interface IEmailSender
{
    /// <summary>Returns at once. The email is sent in the background.</summary>
    void Send(EmailMessage message);
}

/// <summary>
/// Sends emails one by one in the background, so a slow mail server never slows a request down. The queue is in
/// memory: an email that waits while the server restarts is lost, and the user asks for it again.
/// </summary>
public sealed class EmailQueue(IOptions<EmailOptions> options, ILogger<EmailQueue> logger) : BackgroundService, IEmailSender
{
    private const int Attempts = 3;

    private readonly EmailOptions _options = options.Value;

    private readonly Channel<EmailMessage> _queue = Channel.CreateBounded<EmailMessage>(1000);

    public void Send(EmailMessage message)
    {
        if (!_queue.Writer.TryWrite(message))
        {
            logger.LogError("The email queue is full, \"{Subject}\" was not sent", message.Subject);
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var message in _queue.Reader.ReadAllAsync(stoppingToken))
            {
                await DeliverAsync(message, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task DeliverAsync(EmailMessage message, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await (_options.Host.Length > 0 ? SendSmtpAsync(message, ct) : SaveFileAsync(message, ct));
                return;
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                // the subject only: the address is personal and the text has a secret link
                logger.LogError(ex, "Sending \"{Subject}\" failed, attempt {Attempt} of {Attempts}", message.Subject, attempt, Attempts);
                if (attempt == Attempts)
                {
                    return;
                }
                await Task.Delay(TimeSpan.FromSeconds(5 * attempt), ct);
            }
        }
    }

    private async Task SendSmtpAsync(EmailMessage message, CancellationToken ct)
    {
        using var mail = new MimeMessage { Subject = message.Subject, Body = new TextPart("plain") { Text = message.Text } };
        mail.From.Add(MailboxAddress.Parse(_options.From));
        mail.To.Add(MailboxAddress.Parse(message.To));

        using var smtp = new SmtpClient { Timeout = 20_000 };
        // Only a mail server on this machine may go without TLS.
        var security = _options.Port == 465 ? SecureSocketOptions.SslOnConnect
            : _options.Host is "localhost" or "127.0.0.1" ? SecureSocketOptions.StartTlsWhenAvailable
            : SecureSocketOptions.StartTls;
        await smtp.ConnectAsync(_options.Host, _options.Port, security, ct);
        if (_options.User.Length > 0)
        {
            await smtp.AuthenticateAsync(_options.User, _options.Password, ct);
        }
        await smtp.SendAsync(mail, ct);
        await smtp.DisconnectAsync(true, ct);
    }

    private async Task SaveFileAsync(EmailMessage message, CancellationToken ct)
    {
        Directory.CreateDirectory(_options.Folder);
        var file = Path.Combine(_options.Folder, $"{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid():N}.txt");
        await File.WriteAllTextAsync(file, $"To: {message.To}\nSubject: {message.Subject}\n\n{message.Text}\n", ct);
    }
}
