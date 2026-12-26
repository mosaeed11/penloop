using Penloop.Domain.Projects;

namespace Penloop.Domain.Authorizations;

/// <summary>
/// Scope entries are host patterns: "shop.example.com" (that host only)
/// or "*.example.com" (any subdomain of example.com, not example.com itself).
/// </summary>
public static class ScopeRules
{
    public const int MaxEntries = 100;

    /// <summary>Normalizes one entry and checks it sits inside the verified domain.</summary>
    public static bool TryNormalize(string? entry, string verifiedDomain, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(entry))
        {
            return false;
        }

        var value = entry.Trim();
        var wildcard = value.StartsWith("*.", StringComparison.Ordinal);
        if (!Hostname.TryNormalize(wildcard ? value[2..] : value, out var host))
        {
            return false;
        }

        // We only proved control of the verified domain, so nothing outside it can be tested.
        if (!Hostname.IsWithin(host, verifiedDomain))
        {
            return false;
        }

        normalized = wildcard ? "*." + host : host;
        return true;
    }

    public static bool Matches(string pattern, string host)
    {
        if (pattern.StartsWith("*.", StringComparison.Ordinal))
        {
            return host.EndsWith(pattern[1..], StringComparison.OrdinalIgnoreCase);
        }
        return host.Equals(pattern, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>In scope means: matched by an in-scope entry and by no out-of-scope entry.</summary>
    public static bool IsAllowed(string host, IEnumerable<string> inScope, IEnumerable<string> outOfScope) =>
        inScope.Any(p => Matches(p, host)) && !outOfScope.Any(p => Matches(p, host));
}
