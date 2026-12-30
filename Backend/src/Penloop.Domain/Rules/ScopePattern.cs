namespace Penloop.Domain.Rules;

/// <summary>
/// One line of the scope: "https://app.acme.com/*", "https://app.acme.com/login" or "/billing/*".
/// A line that starts with "/" belongs to the website's own domain. The only wildcard is "*" at the end.
/// "/billing/*" also covers "/billing" itself, so excluding a folder never leaves its front page open.
/// </summary>
public sealed record ScopePattern(string Host, string Path, bool IsPrefix)
{
    public static bool TryParse(string? line, string domain, out ScopePattern pattern)
    {
        pattern = new ScopePattern("", "", false);
        var value = line?.Trim() ?? "";
        if (value.StartsWith('/'))
        {
            value = $"https://{domain}{value}";
        }

        var isPrefix = value.EndsWith('*');
        if (isPrefix)
        {
            value = value[..^1];
        }

        if (value.Contains('*')
            || value.Any(c => char.IsWhiteSpace(c) || char.IsControl(c))
            || !Uri.TryCreate(value, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("https" or "http")
            || !uri.IsDefaultPort
            || uri.Query.Length > 0 || uri.Fragment.Length > 0 || uri.UserInfo.Length > 0
            || !Hostname.IsWithin(uri.IdnHost, domain))
        {
            return false;
        }

        pattern = new ScopePattern(uri.IdnHost.ToLowerInvariant(), PathOf(uri), isPrefix);
        return true;
    }

    public bool Matches(Uri url)
    {
        if (!url.IdnHost.Equals(Host, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var path = PathOf(url);
        return IsPrefix
            ? path.StartsWith(Path, StringComparison.OrdinalIgnoreCase)
              || (Path.EndsWith('/') && path.Equals(Path[..^1], StringComparison.OrdinalIgnoreCase))
            : path.TrimEnd('/').Equals(Path.TrimEnd('/'), StringComparison.OrdinalIgnoreCase);
    }

    public override string ToString() => $"https://{Host}{Path}{(IsPrefix ? "*" : "")}";

    // Decoded and with single slashes, so "/%62illing" and "//billing" can't get around a rule for "/billing".
    public static string PathOf(Uri url)
    {
        var path = Uri.UnescapeDataString(url.AbsolutePath);
        while (path.Contains("//"))
        {
            path = path.Replace("//", "/");
        }
        return path;
    }
}

/// <summary>Decides if one URL may be requested. An exclusion always wins.</summary>
public sealed class ScopeRules
{
    private readonly List<ScopePattern> _included;
    private readonly List<ScopePattern> _excluded;

    public ScopeRules(string domain, IEnumerable<string> included, IEnumerable<string> excluded)
    {
        _included = Parse(included, domain);
        _excluded = Parse(excluded, domain);
    }

    public IReadOnlyList<ScopePattern> Included => _included;

    public bool Allows(Uri url) =>
        url.Scheme is "https" or "http"
        && url.IsDefaultPort
        && !IsAmbiguous(ScopePattern.PathOf(url))
        && _included.Any(p => p.Matches(url))
        && !_excluded.Any(p => p.Matches(url));

    // Encoded dots, backslashes and double encoding: the server may read another path than the one we compare.
    private static bool IsAmbiguous(string path) => path.Contains('\\') || path.Contains('%') || path.Split('/').Any(part => part is "." or "..");

    private static List<ScopePattern> Parse(IEnumerable<string> lines, string domain) => lines
        .Select(line => ScopePattern.TryParse(line, domain, out var pattern)
            ? pattern
            : throw new FormatException($"The scope line \"{line}\" is not valid."))
        .ToList();
}
