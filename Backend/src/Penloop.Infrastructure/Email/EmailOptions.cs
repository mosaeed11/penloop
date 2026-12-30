namespace Penloop.Infrastructure.Email;

public sealed class EmailOptions
{
    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public string User { get; set; } = "";
    public string Password { get; set; } = "";
    public string From { get; set; } = "";

    /// <summary>For development, when there is no Host: every email becomes a text file here.</summary>
    public string Folder { get; set; } = "";

    /// <summary>The address of the website, for the links inside the emails.</summary>
    public string WebsiteUrl { get; set; } = "";

    public bool IsValid() =>
        (Host.Length > 0 ? From.Contains('@') : Folder.Length > 0)
        && Uri.TryCreate(WebsiteUrl, UriKind.Absolute, out var url) && url.Scheme is "http" or "https";
}
