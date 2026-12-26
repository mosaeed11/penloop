using System.Threading.Channels;
using MailKit.Net.Smtp;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MimeKit;
using Penloop.Infrastructure.Common;

namespace Penloop.Infrastructure.Email;

public sealed record QueuedEmail(string To, string Subject, string HtmlBody);

/// <summary>Delivers one message. Throws when the server refuses it or can't be reached.</summary>
public interface IEmailTransport
{
    Task DeliverAsync(QueuedEmail email, CancellationToken ct);
}

/// <summary>
/// Sends emails outside the request. Talking to a mail server takes long enough to notice, and
/// forgot-password must not answer slower for an email that has an account.
/// The queue is in memory on purpose: the messages carry reset links, which shouldn't be stored in a
/// job table. A restart loses what is waiting, and the person asks for a new link.
/// </summary>
public sealed class EmailQueue(IEmailTransport transport, TimeProvider clock, ILogger<EmailQueue> logger) : BackgroundService, IEmailSender
{
    private const int Capacity = 1000;
    private static readonly TimeSpan[] RetryAfter = [TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30)];

    private readonly Channel<Attempt> _ready = Channel.CreateUnbounded<Attempt>(new UnboundedChannelOptions { SingleReader = true });
    private int _held; // ready, being sent or waiting for another try

    private sealed record Attempt(QueuedEmail Email, int Failures);

    public Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct)
    {
        if (Interlocked.Increment(ref _held) > Capacity)
        {
            Interlocked.Decrement(ref _held);
            throw new InvalidOperationException("The email queue is full.");
        }
        _ready.Writer.TryWrite(new Attempt(new QueuedEmail(to, subject, htmlBody), 0));
        return Task.CompletedTask;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var attempt in _ready.Reader.ReadAllAsync(stoppingToken))
        {
            await DeliverAsync(attempt, stoppingToken);
        }
    }

    private async Task DeliverAsync(Attempt attempt, CancellationToken ct)
    {
        try
        {
            await transport.DeliverAsync(attempt.Email, ct);
            Interlocked.Decrement(ref _held);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // Never log the recipient, subject or body: the body has a link into the account. A mail
            // server's refusal usually repeats the address, so only its code is logged.
            var reason = ex switch
            {
                SmtpCommandException refused => $"the server answered {(int)refused.StatusCode}",
                ParseException => "the address can't be read",
                _ => $"{ex.GetType().Name}: {ex.Message}"
            };
            var permanent = ex is ParseException or SmtpCommandException { StatusCode: >= (SmtpStatusCode)500 };

            if (permanent || attempt.Failures == RetryAfter.Length)
            {
                Interlocked.Decrement(ref _held);
                logger.LogError("An email was dropped after {Attempts} attempts: {Reason}", attempt.Failures + 1, reason);
                return;
            }
            var delay = RetryAfter[attempt.Failures];
            logger.LogWarning("Delivering an email failed, trying again in {Delay}: {Reason}", delay, reason);
            _ = RetryLaterAsync(attempt with { Failures = attempt.Failures + 1 }, delay, ct);
        }
    }

    /// <summary>Waits outside the queue, so one email that keeps failing doesn't hold up the ones behind it.</summary>
    private async Task RetryLaterAsync(Attempt attempt, TimeSpan delay, CancellationToken ct)
    {
        try
        {
            await Task.Delay(delay, clock, ct);
            _ready.Writer.TryWrite(attempt);
        }
        catch (OperationCanceledException)
        {
            // the server is stopping; what is waiting is lost, as above
        }
    }
}
