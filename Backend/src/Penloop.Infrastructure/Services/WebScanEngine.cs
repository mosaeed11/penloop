using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Penloop.Domain.Entities;
using Penloop.Domain.Enums;
using Penloop.Domain.Rules;

namespace Penloop.Infrastructure.Services;

public sealed record ScanTarget(string Domain, ScopeRules Scope, TestLevel Level, IReadOnlyCollection<string> KnownAssets);

public sealed record ScanOutput(IReadOnlyList<Finding> Findings, IReadOnlySet<string> TestedAssets);

public interface IScanEngine
{
    Task<ScanOutput> RunAsync(ScanTarget target, Func<int, Task> reportProgress, CancellationToken ct);
}

/// <summary>The scan could not finish. The message is shown to the client.</summary>
public sealed class ScanStoppedException(string message) : Exception(message);

/// <summary>
/// Safe checks only: it sends plain GET requests, never a form, a login or an attack payload.
/// Passive reads what the pages already answer. Standard also asks for files that should not be public and
/// checks CORS. Aggressive does the same on more pages and faster.
/// </summary>
public sealed partial class WebScanEngine(IHttpClientFactory clients) : IScanEngine
{
    public const string HttpClientName = "scanner";

    private const int MaxBodyBytes = 512 * 1024;
    private const int MaxServerErrors = 5;

    public async Task<ScanOutput> RunAsync(ScanTarget target, Func<int, Task> reportProgress, CancellationToken ct)
    {
        using var http = clients.CreateClient(HttpClientName);
        var run = new Run(http, target, reportProgress);
        await run.ExecuteAsync(ct);
        return new ScanOutput(run.Findings, run.Tested);
    }

    private sealed class Run(HttpClient http, ScanTarget target, Func<int, Task> reportProgress)
    {
        private readonly (int MaxPages, TimeSpan Delay) _limits = target.Level switch
        {
            TestLevel.Passive => (10, TimeSpan.FromMilliseconds(500)),
            TestLevel.Standard => (25, TimeSpan.FromMilliseconds(200)),
            _ => (60, TimeSpan.FromMilliseconds(125))
        };

        private readonly Queue<Uri> _queue = new();
        private readonly HashSet<string> _queued = new(StringComparer.Ordinal);
        private readonly HashSet<string> _hosts = new(StringComparer.OrdinalIgnoreCase);
        private int _serverErrors;

        public List<Finding> Findings { get; } = [];
        public HashSet<string> Tested { get; } = [];

        public async Task ExecuteAsync(CancellationToken ct)
        {
            foreach (var pattern in target.Scope.Included)
            {
                Enqueue(new Uri($"https://{pattern.Host}{Uri.EscapeDataString(pattern.Path).Replace("%2F", "/")}"));
            }
            foreach (var asset in target.KnownAssets)
            {
                // look again at the exact pages that had a problem last time
                if (!asset.EndsWith('*') && Uri.TryCreate(asset, UriKind.Absolute, out var url) && url.Scheme == "https")
                {
                    Enqueue(url);
                }
            }

            if (_queue.Count == 0)
            {
                throw new ScanStoppedException("The scope does not leave any page to test.");
            }

            var (pages, progress) = (0, 0);
            while (_queue.Count > 0 && pages < _limits.MaxPages)
            {
                var url = _queue.Dequeue();
                pages++;
                // new links make the list longer, but the bar on the screen must not go back
                progress = Math.Max(progress, 80 * pages / Math.Max(10, Math.Min(_limits.MaxPages, pages + _queue.Count)));
                await reportProgress(progress);

                var page = await GetAsync(url, null, ct);
                if (page is null)
                {
                    continue;
                }

                if (page.Status < 500)
                {
                    Tested.Add(url.AbsoluteUri);
                }

                foreach (var link in page.Links)
                {
                    Enqueue(link);
                }

                CheckCookies(page);

                // Headers are set for the whole site, so one good page per host is enough.
                if (page.Status is >= 200 and < 300 && _hosts.Add(url.Host))
                {
                    CheckHeaders(page);
                    Tested.Add(WholeHost(url));
                    await CheckPlainHttpAsync(url, ct);
                    if (target.Level != TestLevel.Passive)
                    {
                        await CheckCorsAsync(url, ct);
                        await CheckExposedFilesAsync(url, ct);
                    }
                }
            }

            if (_hosts.Count == 0)
            {
                throw new ScanStoppedException("No page in the scope could be opened, so nothing was tested.");
            }

            await reportProgress(90);
        }

        private void Enqueue(Uri url)
        {
            url = new UriBuilder(url) { Query = "", Fragment = "" }.Uri;
            if (url.Scheme == "https" && target.Scope.Allows(url) && !ChangesState().IsMatch(url.AbsolutePath) && _queued.Add(url.AbsoluteUri))
            {
                _queue.Enqueue(url);
            }
        }

        // ---- checks ----

        private void CheckHeaders(Page page)
        {
            var asset = WholeHost(page.Url);

            if (page.Header("Strict-Transport-Security") is null)
            {
                Add(Severity.Medium, "Missing Strict-Transport-Security header", asset,
                    page.Evidence("Strict-Transport-Security: (not set)"),
                    "A browser may open the site over plain HTTP first, where someone on the same network can read or change the traffic.",
                    "Send \"Strict-Transport-Security: max-age=31536000; includeSubDomains\" on every HTTPS response.");
            }

            var csp = page.Header("Content-Security-Policy");
            if (csp is null)
            {
                Add(Severity.Low, "Missing Content-Security-Policy header", asset,
                    page.Evidence("Content-Security-Policy: (not set)"),
                    "If an attacker manages to put a script in a page, nothing in the browser stops it from running.",
                    "Add a Content-Security-Policy that lists where scripts and styles may come from. Try it with Content-Security-Policy-Report-Only first.");
            }

            if (page.Header("X-Frame-Options") is null && csp?.Contains("frame-ancestors", StringComparison.OrdinalIgnoreCase) != true)
            {
                Add(Severity.Medium, "The site can be shown inside a frame", asset,
                    page.Evidence("X-Frame-Options: (not set)"),
                    "Another website can load yours in a hidden frame and trick a signed-in user into clicking on it (clickjacking).",
                    "Send \"Content-Security-Policy: frame-ancestors 'self'\" or \"X-Frame-Options: SAMEORIGIN\".");
            }

            if (page.Header("X-Content-Type-Options") is null)
            {
                Add(Severity.Low, "Missing X-Content-Type-Options header", asset,
                    page.Evidence("X-Content-Type-Options: (not set)"),
                    "A browser may guess the type of an uploaded file and run it as a script.",
                    "Send \"X-Content-Type-Options: nosniff\" on every response.");
            }

            foreach (var name in new[] { "Server", "X-Powered-By", "X-AspNet-Version" })
            {
                if (page.Header(name) is { } value && value.Any(char.IsDigit))
                {
                    Add(Severity.Low, $"The {name} header shows a software version", asset,
                        page.Evidence($"{name}: {value}"),
                        "An attacker can look up known problems of that exact version.",
                        $"Remove the {name} header, or the version number in it, in the web server settings.");
                }
            }
        }

        private void CheckCookies(Page page)
        {
            foreach (var cookie in page.Cookies)
            {
                var parts = cookie.Split(';', StringSplitOptions.TrimEntries);
                var name = parts[0].Split('=')[0];
                var attributes = parts.Skip(1).Select(p => p.Split('=')[0]).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var evidence = page.Evidence($"Set-Cookie: {string.Join("; ", parts.Skip(1).Prepend($"{name}=[hidden]"))}");
                var asset = WholeHost(page.Url);

                if (!attributes.Contains("Secure"))
                {
                    Add(Severity.Medium, $"Cookie \"{name}\" is missing the Secure attribute", asset, evidence,
                        "The browser also sends this cookie over plain HTTP, where it can be read on the network.",
                        "Add the Secure attribute to the cookie.");
                }
                if (!attributes.Contains("HttpOnly"))
                {
                    Add(Severity.Low, $"Cookie \"{name}\" is missing the HttpOnly attribute", asset, evidence,
                        "Any script on the page can read this cookie, including a script an attacker managed to add.",
                        "Add the HttpOnly attribute, unless your own JavaScript has to read the cookie.");
                }
                if (!attributes.Contains("SameSite"))
                {
                    Add(Severity.Low, $"Cookie \"{name}\" is missing the SameSite attribute", asset, evidence,
                        "Some browsers send this cookie with requests that start on another website, which helps cross-site request forgery.",
                        "Add \"SameSite=Lax\", or \"Strict\" if no other site links into a signed-in page.");
                }
            }
        }

        private async Task CheckPlainHttpAsync(Uri url, CancellationToken ct)
        {
            var plain = new Uri($"http://{url.Host}/");
            if (!target.Scope.Allows(plain))
            {
                return;
            }

            var page = await GetAsync(plain, null, ct);
            Tested.Add(plain.AbsoluteUri);
            if (page is { Status: >= 200 and < 300 })
            {
                Add(Severity.Medium, "The site answers over plain HTTP", plain.AbsoluteUri,
                    page.Evidence(),
                    "Visitors who open the http:// address stay on a connection anyone on the network can read or change.",
                    "Redirect every http:// address to https:// with a 301.");
            }
        }

        private async Task CheckCorsAsync(Uri url, CancellationToken ct)
        {
            const string origin = "https://cors-check.penloop.invalid";
            var page = await GetAsync(url, origin, ct);
            if (page?.Header("Access-Control-Allow-Origin") == origin
                && string.Equals(page.Header("Access-Control-Allow-Credentials"), "true", StringComparison.OrdinalIgnoreCase))
            {
                Add(Severity.High, "Any website can read signed-in responses (CORS)", WholeHost(url),
                    page.Evidence($"(sent) Origin: {origin}", $"Access-Control-Allow-Origin: {origin}", "Access-Control-Allow-Credentials: true"),
                    "A malicious page can call your site with the visitor's own session and read the answer.",
                    "Compare the Origin header with a fixed list of your own sites before sending it back.");
            }
        }

        private async Task CheckExposedFilesAsync(Uri url, CancellationToken ct)
        {
            var git = new Uri(url, "/.git/HEAD");
            if (await GetFileAsync(git, ct) is { } head && head.Status == 200 && head.Body.StartsWith("ref: refs/", StringComparison.Ordinal))
            {
                Add(Severity.High, "The Git folder is public", git.AbsoluteUri, head.Evidence(head.Body.Split('\n')[0]),
                    "Anyone can download the source code and its history, with any password that was ever committed.",
                    "Block /.git in the web server and deploy without it. Change any secret that was in the repository.");
            }

            var env = new Uri(url, "/.env");
            if (await GetFileAsync(env, ct) is { } file && file.Status == 200 && !file.IsHtml && EnvLine().Matches(file.Body) is { Count: > 0 } lines)
            {
                // names only: the report must not become a second copy of the secrets
                var names = lines.Take(5).Select(m => $"{m.Groups[1].Value}=[hidden]").ToArray();
                Add(Severity.Critical, "The .env file is public", env.AbsoluteUri, file.Evidence(names),
                    "Anyone can read the passwords and keys of the application.",
                    "Remove the file from the public folder, then change every password and key in it.");
            }
        }

        private async Task<Page?> GetFileAsync(Uri url, CancellationToken ct)
        {
            if (!target.Scope.Allows(url))
            {
                return null;
            }

            var page = await GetAsync(url, null, ct);
            if (page is { Status: < 500 })
            {
                Tested.Add(url.AbsoluteUri);
            }
            return page;
        }

        private void Add(Severity severity, string title, string asset, string evidence, string impact, string fix)
        {
            title = title.Length > 255 ? title[..255] : title;
            asset = asset.Length > 500 ? asset[..500] : asset;
            if (Findings.All(f => f.Key != (title, asset)))
            {
                Findings.Add(new Finding
                {
                    Title = title,
                    Severity = severity,
                    AffectedAsset = asset,
                    EvidencePayload = evidence,
                    ImpactSummary = impact,
                    SuggestedFix = fix
                });
            }
        }

        // ---- requests ----

        /// <summary>Every request goes through here: the scope is checked again and the speed limit applied.</summary>
        private async Task<Page?> GetAsync(Uri url, string? origin, CancellationToken ct)
        {
            if (!target.Scope.Allows(url))
            {
                throw new InvalidOperationException($"{url} is outside the scope.");
            }

            await Task.Delay(_limits.Delay, ct);

            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            if (origin is not null)
            {
                request.Headers.Add("Origin", origin);
            }

            Page page;
            try
            {
                using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
                page = await Page.ReadAsync(url, response, ct);
            }
            catch (Exception ex) when (ex is HttpRequestException or IOException || (ex is OperationCanceledException && !ct.IsCancellationRequested))
            {
                return null; // no answer from this page
            }

            _serverErrors = page.Status >= 500 ? _serverErrors + 1 : 0;
            if (_serverErrors >= MaxServerErrors)
            {
                throw new ScanStoppedException($"The scan stopped because the website answered with {MaxServerErrors} server errors in a row.");
            }
            return page;
        }

        private static string WholeHost(Uri url) => $"https://{url.Host}/*";
    }

    private sealed record Page(Uri Url, int Status, Dictionary<string, string> Headers, IReadOnlyList<string> Cookies, string Body)
    {
        public bool IsHtml => Header("Content-Type")?.Contains("html", StringComparison.OrdinalIgnoreCase) == true;

        public string? Header(string name) => Headers.GetValueOrDefault(name);

        public IEnumerable<Uri> Links
        {
            get
            {
                var links = IsHtml ? Href().Matches(Body).Select(m => WebUtility.HtmlDecode(m.Groups[1].Value)) : [];
                foreach (var link in Header("Location") is { } location ? links.Prepend(location) : links)
                {
                    if (Uri.TryCreate(Url, link, out var url))
                    {
                        yield return url;
                    }
                }
            }
        }

        public string Evidence(params string[] lines) =>
            string.Join('\n', new[] { $"GET {Url.PathAndQuery} HTTP/1.1", $"Host: {Url.Host}", "", $"HTTP {Status}" }.Concat(lines));

        public static async Task<Page> ReadAsync(Uri url, HttpResponseMessage response, CancellationToken ct)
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
            return new Page(url, (int)response.StatusCode, headers, cookies, Encoding.UTF8.GetString(buffer, 0, length));
        }
    }

    // A crawler must not follow a link that does something.
    [GeneratedRegex(@"log-?out|sign-?out|delete|remove|unsubscribe|cancel", RegexOptions.IgnoreCase)]
    private static partial Regex ChangesState();

    [GeneratedRegex(@"<a\s[^>]*?href\s*=\s*[""']([^""'#][^""']*)[""']", RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 2000)]
    private static partial Regex Href();

    [GeneratedRegex(@"^([A-Z][A-Z0-9_]{2,60})=.+$", RegexOptions.Multiline, matchTimeoutMilliseconds: 2000)]
    private static partial Regex EnvLine();
}
