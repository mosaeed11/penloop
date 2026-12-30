using System.Globalization;
using System.Net;

namespace Penloop.Domain.Rules;

/// <summary>Turns "https://App.Acme.com/" or "app.acme.com." into one form: "app.acme.com".</summary>
public static class Hostname
{
    private static readonly IdnMapping Idn = new();

    public static bool TryNormalize(string? input, out string hostname)
    {
        hostname = "";
        var value = input?.Trim() ?? "";

        if (value.Contains("://", StringComparison.Ordinal))
        {
            if (!Uri.TryCreate(value, UriKind.Absolute, out var uri))
            {
                return false;
            }
            value = uri.Host;
        }

        value = value.TrimEnd('.').ToLowerInvariant();

        // an IP address or "localhost" has no TXT record to verify
        if (IPAddress.TryParse(value, out _) || !value.Contains('.'))
        {
            return false;
        }

        try
        {
            value = Idn.GetAscii(value);
        }
        catch (ArgumentException)
        {
            return false;
        }

        if (value.Length > 253 || !value.Split('.').All(IsValidLabel))
        {
            return false;
        }

        hostname = value;
        return true;
    }

    public static bool IsWithin(string host, string root) =>
        host.Equals(root, StringComparison.OrdinalIgnoreCase)
        || host.EndsWith("." + root, StringComparison.OrdinalIgnoreCase);

    private static bool IsValidLabel(string label) =>
        label.Length is > 0 and <= 63
        && label[0] != '-'
        && label[^1] != '-'
        && label.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-');
}
