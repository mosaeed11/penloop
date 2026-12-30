using Microsoft.Extensions.Options;

namespace Penloop.Infrastructure.Email;

public sealed record EmailMessage(string To, string Subject, string Text);

/// <summary>The text of every email the API sends. Plain text, so a name inside it can't become a link or HTML.</summary>
public sealed class EmailMessages(IOptions<EmailOptions> options)
{
    private readonly string _website = options.Value.WebsiteUrl.TrimEnd('/');

    public EmailMessage ResetPassword(string to, string token) => new(to, "Reset your PenLoop password", $"""
        Someone asked to reset the password of your PenLoop account.

        Choose a new password here. The link works once, for one hour:
        {_website}/reset-password#token={token}

        If it was not you, ignore this email. Your password stays the same.
        """);

    public EmailMessage Invitation(string to, string organization, string token) => new(to, "You are invited to PenLoop", $"""
        You are invited to join "{OneLine(organization)}" on PenLoop.

        Create your account here. The link works once, for 7 days:
        {_website}/accept-invitation#token={token}

        If you don't know this organization, ignore this email.
        """);

    public EmailMessage ReviewReady(string to, string domain, int cycle) => new(to, $"The expert review of {domain} is ready", $"""
        The expert finished the review of {domain}, cycle #{cycle}.

        Sign in to read it:
        {_website}/login
        """);

    private static string OneLine(string text) => string.Concat(text.Select(c => char.IsControl(c) ? ' ' : c));
}
