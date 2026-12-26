using System.Globalization;
using System.Net;

namespace Penloop.Domain.Projects;

/// <summary>
/// Turns what the client typed ("https://Shop.Example.com/", "shop.example.com.") into one
/// canonical form ("shop.example.com"), so the same site always compares equal.
/// </summary>
public static class Hostname
{
    public const int MaxLength = 253;

    private static readonly IdnMapping Idn = new();

    public static bool TryNormalize(string? input, out string hostname)
    {
        hostname = string.Empty;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var value = input.Trim();

        // accept a pasted URL and keep only the host
        if (value.Contains("://", StringComparison.Ordinal))
        {
            if (!Uri.TryCreate(value, UriKind.Absolute, out var uri))
            {
                return false;
            }
            value = uri.Host;
        }

        value = value.TrimEnd('.').ToLowerInvariant();

        // an IP or a single name like "localhost" can't hold a TXT record we can verify
        if (IPAddress.TryParse(value, out _) || !value.Contains('.'))
        {
            return false;
        }

        try
        {
            value = Idn.GetAscii(value); // "مثال.مصر" -> "xn--mgbh0fb.xn--wgbh1c"
        }
        catch (ArgumentException)
        {
            return false;
        }

        if (value.Length > MaxLength || !value.Split('.').All(IsValidLabel))
        {
            return false;
        }

        hostname = value;
        return true;
    }

    /// <summary>True when <paramref name="host"/> is <paramref name="root"/> itself or one of its subdomains.</summary>
    public static bool IsWithin(string host, string root) =>
        host.Equals(root, StringComparison.OrdinalIgnoreCase)
        || host.EndsWith("." + root, StringComparison.OrdinalIgnoreCase);

    private static bool IsValidLabel(string label) =>
        label.Length is > 0 and <= 63
        && label[0] != '-'
        && label[^1] != '-'
        && label.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-');
}
