using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.WebUtilities;

namespace Penloop.Infrastructure.Services;

/// <summary>One answer of a scanned website: its headers, cookies and the start of its body.</summary>
internal sealed partial record ScannedPage(
    Uri Url, int Status, Dictionary<string, string> Headers, IReadOnlyList<string> Cookies, string Body)
{
    private const int MaxBodyBytes = 512 * 1024;

    public bool IsHtml => Header("Content-Type")?.Contains("html", StringComparison.OrdinalIgnoreCase) == true;

    public string? Header(string name) => Headers.GetValueOrDefault(name);

    public IEnumerable<Uri> Links
    {
        get
        {
            var links = IsHtml ? Matches(Href(), Body).Select(m => WebUtility.HtmlDecode(m.Groups[1].Value)) : [];
            foreach (var link in Header("Location") is { } location ? links.Prepend(location) : links)
            {
                if (Uri.TryCreate(Url, link, out var url))
                {
                    yield return url;
                }
            }
        }
    }

    /// <summary>GET forms as links, with the values they start with. A form with a password is a login and is left alone.</summary>
    public IEnumerable<Uri> SearchForms
    {
        get
        {
            foreach (var form in IsHtml ? Matches(Form(), Body) : [])
            {
                var (tag, content) = (form.Groups[1].Value, form.Groups[2].Value);
                var inputs = Matches(Input(), content).Select(m => m.Value).ToList();
                if (Attribute(tag, "method") is { } method && !method.Equals("get", StringComparison.OrdinalIgnoreCase)
                    || inputs.Any(i => Attribute(i, "type")?.ToLowerInvariant() is "password" or "file"))
                {
                    continue;
                }

                var query = inputs.Where(i => Attribute(i, "name") is { Length: > 0 })
                    .Select(i => new KeyValuePair<string, string?>(Attribute(i, "name")!, Attribute(i, "value") ?? ""));
                if (Uri.TryCreate(Url, Attribute(tag, "action") ?? "", out var action))
                {
                    yield return new Uri(QueryHelpers.AddQueryString(action.AbsoluteUri, query));
                }
            }
        }
    }

    /// <summary>A page that is built to make a regex slow gives fewer links. It doesn't stop the scan.</summary>
    private static List<Match> Matches(Regex regex, string text)
    {
        var found = new List<Match>();
        try
        {
            foreach (Match match in regex.Matches(text))
            {
                found.Add(match);
            }
        }
        catch (RegexMatchTimeoutException)
        {
        }
        return found;
    }

    private static string? Attribute(string tag, string name)
    {
        var match = Regex.Match(tag, $@"\s{name}\s*=\s*(?:""([^""]*)""|'([^']*)'|([^\s>""']+))", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(2));
        return match.Success ? WebUtility.HtmlDecode(match.Groups[1].Value + match.Groups[2].Value + match.Groups[3].Value) : null;
    }

    public string Evidence(params string[] lines) =>
        string.Join('\n', new[] { $"GET {Url.PathAndQuery} HTTP/1.1", $"Host: {Url.Host}", "", $"HTTP {Status}" }.Concat(lines));

    public static async Task<ScannedPage> ReadAsync(Uri url, HttpResponseMessage response, CancellationToken ct)
    {
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, values) in response.Headers.Concat(response.Content.Headers))
        {
            headers[name] = string.Join(", ", values);
        }
        var cookies = response.Headers.TryGetValues("Set-Cookie", out var found) ? found.ToList() : [];

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        var buffer = new byte[MaxBodyBytes];
        var length = await stream.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, ct);
        return new ScannedPage(url, (int)response.StatusCode, headers, cookies, Encoding.UTF8.GetString(buffer, 0, length));
    }

    [GeneratedRegex(@"<a\s[^>]*?href\s*=\s*[""']([^""'#][^""']*)[""']", RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 2000)]
    private static partial Regex Href();

    [GeneratedRegex(@"<form\b([^>]*)>(.*?)</form>", RegexOptions.IgnoreCase | RegexOptions.Singleline, matchTimeoutMilliseconds: 2000)]
    private static partial Regex Form();

    [GeneratedRegex(@"<(?:input|select|textarea)\b[^>]*>", RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 2000)]
    private static partial Regex Input();
}
