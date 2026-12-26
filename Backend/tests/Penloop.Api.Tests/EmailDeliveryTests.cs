using System.Net;
using System.Net.Sockets;
using System.Text;
using MailKit.Net.Smtp;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Penloop.Api.Common;
using Penloop.Api.Features.Account;
using Penloop.Api.Features.Auth;
using Penloop.Domain.Organizations;
using Penloop.Infrastructure.Email;

namespace Penloop.Api.Tests;

public sealed class EmailDeliveryTests
{
    private const string Link = "https://app.example.test/reset-password?token=secret-token";
    private static readonly QueuedEmail Email = new("someone@example.test", "Reset your password", $"<a href=\"{Link}\">Choose a new password</a>");

    [Fact]
    public async Task A_message_reaches_the_mail_server()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var received = AcceptOneMessageAsync(listener);

        await Transport(listener, SmtpSecurity.None).DeliverAsync(Email, CancellationToken.None);

        var conversation = await received.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Contains("MAIL FROM:<no-reply@example.test>", conversation);
        Assert.Contains("RCPT TO:<someone@example.test>", conversation);
        Assert.Contains("Subject: Reset your password", conversation);
        Assert.Contains("Choose a new password", conversation);
    }

    [Fact]
    public async Task Nothing_is_sent_when_the_server_has_no_tls()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var received = AcceptOneMessageAsync(listener);

        await Assert.ThrowsAsync<NotSupportedException>(() => Transport(listener, SmtpSecurity.StartTls).DeliverAsync(Email, CancellationToken.None));

        Assert.DoesNotContain("MAIL FROM", await received.WaitAsync(TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public async Task A_failed_delivery_is_tried_again()
    {
        var transport = new FlakyTransport(new SocketException(), new SocketException());
        using var queue = new EmailQueue(transport, new NoWaiting(), new ListLogger());
        await queue.StartAsync(CancellationToken.None);
        await queue.SendAsync(Email.To, Email.Subject, Email.HtmlBody, CancellationToken.None);
        await transport.Delivered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await queue.StopAsync(CancellationToken.None);
        Assert.Equal(3, transport.Attempts);
    }

    [Fact]
    public async Task An_email_waiting_for_another_try_does_not_hold_up_the_next_one()
    {
        // real waiting times: the first email is not tried again for 5 seconds
        var transport = new FlakyTransport(new SocketException());
        using var queue = new EmailQueue(transport, TimeProvider.System, new ListLogger());
        await queue.StartAsync(CancellationToken.None);
        await queue.SendAsync(Email.To, Email.Subject, Email.HtmlBody, CancellationToken.None);
        await queue.SendAsync("marker@example.test", "", "", CancellationToken.None);

        await transport.MarkerSeen.Task.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal(1, transport.Attempts);
        await queue.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task An_address_that_cannot_be_read_is_dropped_at_once()
    {
        var log = new ListLogger();
        var unreadable = Assert.Throws<MimeKit.ParseException>(() => MimeKit.MailboxAddress.Parse("a b@example.test"));
        var transport = new FlakyTransport(unreadable);

        await SendThroughQueueAsync(transport, log);

        Assert.Equal(1, transport.Attempts);
        Assert.Single(log.Lines, l => l.Contains("dropped"));
    }

    [Fact]
    public async Task The_queue_refuses_more_than_it_can_hold()
    {
        using var queue = new EmailQueue(new FlakyTransport(), TimeProvider.System, new ListLogger()); // not started, so nothing leaves
        for (var i = 0; i < 1000; i++)
        {
            await queue.SendAsync(Email.To, "", "", CancellationToken.None);
        }
        await Assert.ThrowsAsync<InvalidOperationException>(() => queue.SendAsync(Email.To, "", "", CancellationToken.None));
    }

    [Theory]
    [InlineData("someone@example.test", true)]
    [InlineData(" someone@example.test ", true)] // trimmed before it is stored
    [InlineData("o'brien+shop@example.test", true)]
    [InlineData("\u00fcmit@example.test", true)]
    [InlineData("a b@example.test", false)]
    [InlineData("a,b@example.test", false)]
    [InlineData("a;b@example.test", false)]
    [InlineData("a..b@example.test", false)]
    [InlineData("<a@example.test", false)]
    [InlineData("Name <a@example.test>", false)]
    [InlineData("a@exa mple.test", false)]
    public void Only_addresses_we_can_write_to_can_register_or_be_invited(string email, bool ok)
    {
        var register = new RegisterRequestValidator().Validate(new RegisterRequest("Someone", email, "Str0ng-Passw0rd!", "Shop", "1"));
        var invite = new InviteMemberRequestValidator().Validate(new InviteMemberRequest(email, OrgRole.Member));

        Assert.Equal(ok, register.IsValid);
        Assert.Equal(ok, invite.IsValid);
        if (ok)
        {
            Assert.True(MimeKit.MailboxAddress.TryParse(email.Trim(), out _)); // the mail library agrees
        }
    }

    [Fact]
    public async Task A_refused_address_is_dropped_at_once_and_the_log_has_no_address_or_link()
    {
        var log = new ListLogger();
        var transport = new FlakyTransport(new SmtpCommandException(
            SmtpErrorCode.RecipientNotAccepted, SmtpStatusCode.MailboxUnavailable, $"<{Email.To}>: user unknown"));

        await SendThroughQueueAsync(transport, log);

        Assert.Equal(1, transport.Attempts);
        var line = Assert.Single(log.Lines, l => l.Contains("dropped"));
        Assert.Contains("550", line);
        Assert.DoesNotContain(Email.To, line);
        Assert.DoesNotContain("secret-token", line);
    }

    [Theory]
    [InlineData("smtp.example.test", SmtpSecurity.None, "a@example.test", null, null, false)] // reset links in the clear
    [InlineData("localhost", SmtpSecurity.None, "a@example.test", null, null, true)]
    [InlineData("smtp.example.test", SmtpSecurity.StartTls, "a@example.test", "user", "pass", true)]
    [InlineData("smtp.example.test", SmtpSecurity.StartTls, "a@example.test", "user", null, false)]
    [InlineData("smtp.example.test", SmtpSecurity.StartTls, "", null, null, false)]
    public void Settings_that_cannot_work_are_refused(string host, SmtpSecurity security, string from, string? user, string? password, bool ok)
    {
        var options = new SmtpOptions { Host = host, Security = security, FromAddress = from, UserName = user, Password = password };
        Assert.Equal(ok, new SmtpOptionsCheck().Validate(null, options).Succeeded);
    }

    private static SmtpTransport Transport(TcpListener listener, SmtpSecurity security) => new(Options.Create(new SmtpOptions
    {
        Host = "127.0.0.1",
        Port = ((IPEndPoint)listener.LocalEndpoint).Port,
        Security = security,
        FromAddress = "no-reply@example.test"
    }));

    /// <summary>Queues the test email, then a marker: when the marker arrives, the first one had its turn.</summary>
    private static async Task SendThroughQueueAsync(FlakyTransport transport, ILogger<EmailQueue> log)
    {
        using var queue = new EmailQueue(transport, new NoWaiting(), log);
        await queue.StartAsync(CancellationToken.None);
        await queue.SendAsync(Email.To, Email.Subject, Email.HtmlBody, CancellationToken.None);
        await queue.SendAsync("marker@example.test", "", "", CancellationToken.None);
        await transport.MarkerSeen.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await queue.StopAsync(CancellationToken.None);
    }

    /// <summary>The smallest SMTP server that can take a message. Returns everything the client said.</summary>
    private static async Task<string> AcceptOneMessageAsync(TcpListener listener)
    {
        using var connection = await listener.AcceptTcpClientAsync();
        await using var stream = connection.GetStream();
        using var reader = new StreamReader(stream, Encoding.UTF8);
        await using var writer = new StreamWriter(stream, new UTF8Encoding(false)) { NewLine = "\r\n", AutoFlush = true };
        var said = new StringBuilder();
        var inMessage = false;

        await writer.WriteLineAsync("220 test");
        while (await reader.ReadLineAsync() is { } line)
        {
            said.AppendLine(line);
            if (inMessage)
            {
                if (line == ".")
                {
                    inMessage = false;
                    await writer.WriteLineAsync("250 queued");
                }
                continue;
            }
            if (line.StartsWith("DATA"))
            {
                inMessage = true;
                await writer.WriteLineAsync("354 go on");
            }
            else if (line.StartsWith("QUIT"))
            {
                await writer.WriteLineAsync("221 bye");
                break;
            }
            else
            {
                await writer.WriteLineAsync("250 ok");
            }
        }
        return said.ToString();
    }

    private sealed class FlakyTransport(params Exception[] failures) : IEmailTransport
    {
        private readonly Queue<Exception> _failures = new(failures);

        public int Attempts { get; private set; }
        public TaskCompletionSource Delivered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource MarkerSeen { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task DeliverAsync(QueuedEmail email, CancellationToken ct)
        {
            if (email.To.StartsWith("marker"))
            {
                MarkerSeen.SetResult();
                return Task.CompletedTask;
            }
            Attempts++;
            if (_failures.TryDequeue(out var failure))
            {
                return Task.FromException(failure);
            }
            Delivered.TrySetResult();
            return Task.CompletedTask;
        }
    }

    private sealed class NoWaiting : TimeProvider
    {
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
            base.CreateTimer(callback, state, TimeSpan.Zero, period);
    }

    private sealed class ListLogger : ILogger<EmailQueue>
    {
        public System.Collections.Concurrent.ConcurrentQueue<string> Lines { get; } = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Lines.Enqueue(formatter(state, exception) + exception);
    }
}
