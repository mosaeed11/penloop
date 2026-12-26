using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Penloop.Domain.Findings;

/// <summary>
/// Identifies "the same vulnerability" across scans. Built from where it is and what test found it,
/// never from the title: a scanner that rewords a title must not turn an old finding into a new one.
/// fingerprint = SHA-256( host | normalized endpoint | parameter | test id ), lowercase hex.
/// </summary>
public static partial class FindingFingerprint
{
    public static string Compute(string host, string endpoint, string? parameter, string testId)
    {
        var key = string.Join('|',
            host.Trim().TrimEnd('.').ToLowerInvariant(),
            NormalizeEndpoint(endpoint),
            (parameter ?? string.Empty).Trim().ToLowerInvariant(),
            testId.Trim().ToUpperInvariant());

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key))).ToLowerInvariant();
    }

    /// <summary>
    /// "/Users/42/orders/9f1c...?page=2#top" becomes "/users/{id}/orders/{id}".
    /// Ids in the path change between requests but it is still the same endpoint.
    /// </summary>
    public static string NormalizeEndpoint(string? endpoint)
    {
        if (string.IsNullOrWhiteSpace(endpoint))
        {
            return "/";
        }

        var path = endpoint.Trim();

        // a full URL: keep the path only
        if (Uri.TryCreate(path, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
        {
            path = uri.AbsolutePath;
        }

        var cut = path.IndexOfAny(['?', '#']);
        if (cut >= 0)
        {
            path = path[..cut];
        }

        var segments = path
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Select(s => IdSegment().IsMatch(s) ? "{id}" : s.ToLowerInvariant());

        return "/" + string.Join('/', segments);
    }

    // numbers, GUIDs, and long hex strings (hashes, object ids)
    [GeneratedRegex(@"^(\d+|[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}|[0-9a-fA-F]{16,})$")]
    private static partial Regex IdSegment();
}
