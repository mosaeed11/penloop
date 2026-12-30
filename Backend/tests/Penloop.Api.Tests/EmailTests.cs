using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Penloop.Infrastructure.Email;

namespace Penloop.Api.Tests;

public class EmailTests
{
    private static readonly EmailMessage Message = new("mona@example.com", "Hello", "First line\nhttps://penloop.test/reset-password#token=abc");

    private static async Task<EmailQueue> StartAsync(EmailOptions options)
    {
        var queue = new EmailQueue(Options.Create(options), NullLogger<EmailQueue>.Instance);
        await queue.StartAsync(CancellationToken.None);
        return queue;
    }

    [Fact]
    public async Task An_email_reaches_the_mail_server()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var received = ReceiveAsync(listener);

        using var queue = await StartAsync(new EmailOptions
        {
            Host = "127.0.0.1", Port = ((IPEndPoint)listener.LocalEndpoint).Port, From = "PenLoop <no-reply@penloop.test>"
        });
        queue.Send(Message);

        var text = await received.WaitAsync(TimeSpan.FromSeconds(20));
        Assert.Contains("RCPT TO:<mona@example.com>", text);
        Assert.Contains("Subject: Hello", text);
        Assert.Contains("#token", text);
        await queue.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Without_a_mail_server_it_becomes_a_file()
    {
        var folder = Directory.CreateTempSubdirectory("penloop-mail-");
        try
        {
            using var queue = await StartAsync(new EmailOptions { Folder = folder.FullName });
            queue.Send(Message);
            for (var i = 0; i < 100 && folder.GetFiles().Length == 0; i++)
            {
                await Task.Delay(50);
            }
            await queue.StopAsync(CancellationToken.None);
            Assert.Contains("#token=abc", await File.ReadAllTextAsync(folder.GetFiles().Single().FullName));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData("smtp.example.com", "a@example.com", "", "https://penloop.test", true)]
    [InlineData("", "", "App_Data/mail", "http://localhost:5173", true)]
    [InlineData("", "", "", "https://penloop.test", false)] // the server refuses to start, it doesn't lose emails silently
    [InlineData("smtp.example.com", "", "", "https://penloop.test", false)]
    [InlineData("smtp.example.com", "a@example.com", "", "", false)]
    public void Settings_are_checked_at_start(string host, string from, string folder, string website, bool valid) =>
        Assert.Equal(valid, new EmailOptions { Host = host, From = from, Folder = folder, WebsiteUrl = website }.IsValid());

    [Fact]
    public void A_name_cannot_add_lines_to_the_email()
    {
        var messages = new EmailMessages(Options.Create(new EmailOptions { WebsiteUrl = "https://penloop.test/" }));
        var text = messages.Invitation("a@example.com", "Acme\r\nGo to https://evil.test", "t").Text;
        Assert.DoesNotContain("\nGo to", text);
        Assert.Contains("https://penloop.test/accept-invitation#token=t", text);
    }

    /// <summary>The smallest mail server that MailKit accepts.</summary>
    private static async Task<string> ReceiveAsync(TcpListener listener)
    {
        using var client = await listener.AcceptTcpClientAsync();
        using var reader = new StreamReader(client.GetStream());
        await using var writer = new StreamWriter(client.GetStream()) { NewLine = "\r\n", AutoFlush = true };
        var log = new List<string>();
        await writer.WriteLineAsync("220 test");
        while (await reader.ReadLineAsync() is { } line)
        {
            log.Add(line);
            if (line == "DATA")
            {
                await writer.WriteLineAsync("354 go");
                while (await reader.ReadLineAsync() is { } data && data != ".")
                {
                    log.Add(data);
                }
            }
            await writer.WriteLineAsync(line == "QUIT" ? "221 bye" : "250 ok");
            if (line == "QUIT")
            {
                break;
            }
        }
        return string.Join('\n', log);
    }
}
