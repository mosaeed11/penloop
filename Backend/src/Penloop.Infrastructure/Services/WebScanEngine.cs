using System.Text.RegularExpressions;
using Microsoft.AspNetCore.WebUtilities;
using Penloop.Domain.Entities;
using Penloop.Domain.Enums;
using Penloop.Domain.Rules;

namespace Penloop.Infrastructure.Services;

/// <param name="Known">The open problems of the last scans, by title and asset.</param>
public sealed record ScanTarget(
    string Domain, ScopeRules Scope, TestLevel Level, DateTime AuthorizedUntil, IReadOnlyCollection<(string Title, string Asset)> Known);

/// <param name="CheckedAgain">The known problems this scan really looked for. One that is here and not in Findings is fixed.</param>
public sealed record ScanOutput(IReadOnlyList<Finding> Findings, IReadOnlySet<(string Title, string Asset)> CheckedAgain);

public interface IScanEngine
{
    Task<ScanOutput> RunAsync(ScanTarget target, Func<int, Task> reportProgress, CancellationToken ct);
}

/// <summary>The scan could not finish. The message is shown to the client.</summary>
public sealed class ScanStoppedException(string message) : Exception(message);

/// <summary>
/// It sends GET requests only, never a POST or a login, and nothing that changes data.
/// Passive reads what the pages already answer. Standard also asks for files that should not be public and
/// checks CORS. Aggressive reads more pages, faster, and tries the parameters it finds in links and search
/// forms: one quote for SQL injection and one harmless marker for XSS.
/// </summary>
public sealed partial class WebScanEngine(IHttpClientFactory clients, TimeProvider clock) : IScanEngine
{
    public const string HttpClientName = "scanner";

    private const int MaxServerErrors = 5;
    private const int MaxParameters = 40;
    private const int MaxAssetLength = 500;

    private const string CorsTitle = "Any website can read signed-in responses (CORS)";
    private const string GitFile = "/.git/HEAD";
    private const string EnvFile = "/.env";

    public async Task<ScanOutput> RunAsync(ScanTarget target, Func<int, Task> reportProgress, CancellationToken ct)
    {
        using var http = clients.CreateClient(HttpClientName);
        var run = new Run(http, clock, target, reportProgress);
        await run.ExecuteAsync(ct);
        return new ScanOutput(run.Findings, target.Known.Where(run.LookedFor).ToHashSet());
    }

    private sealed class Run(HttpClient http, TimeProvider clock, ScanTarget target, Func<int, Task> reportProgress)
    {
        private readonly (int MaxPages, TimeSpan Delay) _limits = target.Level switch
        {
            TestLevel.Passive => (10, TimeSpan.FromMilliseconds(500)),
            TestLevel.Standard => (25, TimeSpan.FromMilliseconds(200)),
            _ => (60, TimeSpan.FromMilliseconds(125))
        };

        private readonly Queue<Uri> _queue = new();
        private readonly HashSet<string> _queued = new(StringComparer.Ordinal);
        private readonly Dictionary<string, Parameter> _parameters = new(StringComparer.Ordinal);
        private readonly HashSet<string> _hosts = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _corsHosts = [];
        private readonly HashSet<(string Host, string Title)> _cookies = [];
        private readonly HashSet<string> _tested = [];
        private int _serverErrors;

        public List<Finding> Findings { get; } = [];

        // CORS shares its asset with the header checks, but a passive scan doesn't look at it.
        public bool LookedFor((string Title, string Asset) problem) =>
            (problem.Title == CorsTitle ? _corsHosts : _tested).Contains(problem.Asset);

        public async Task ExecuteAsync(CancellationToken ct)
        {
            foreach (var pattern in target.Scope.Included)
            {
                Enqueue(new Uri($"https://{pattern.Host}{Uri.EscapeDataString(pattern.Path).Replace("%2F", "/")}"));
            }
            foreach (var (_, asset) in target.Known)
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

                // That a public file still opens is not the check of what is in it. CheckExposedFilesAsync does that one.
                if (page.Status is 404 or 410 || (page.Status < 500 && url.AbsolutePath is not (GitFile or EnvFile)))
                {
                    _tested.Add(url.AbsoluteUri);
                }

                foreach (var link in page.Links)
                {
                    Enqueue(link);
                    CollectParameters(link, foundOnPage: true);
                }
                foreach (var form in page.SearchForms)
                {
                    CollectParameters(form, foundOnPage: true);
                }

                CheckCookies(page);

                // Headers are set for the whole site, so one good page per host is enough.
                if (page.Status is >= 200 and < 300 && _hosts.Add(url.Host))
                {
                    CheckHeaders(page);
                    _tested.Add(WholeHost(url));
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

            foreach (var (_, asset) in target.Known)
            {
                // a parameter that had a problem last time, if no page links to it any more
                if (asset.Contains('?') && Uri.TryCreate(asset, UriKind.Absolute, out var url))
                {
                    CollectParameters(url, foundOnPage: false);
                }
            }
            var done = 0;
            foreach (var (asset, parameter) in _parameters)
            {
                await reportProgress(80 + 15 * done++ / _parameters.Count);
                await CheckParameterAsync(asset, parameter, ct);
            }

            await reportProgress(95);
        }

        private void CollectParameters(Uri url, bool foundOnPage)
        {
            if (target.Level != TestLevel.Aggressive || url.Query.Length < 2)
            {
                return;
            }

            var page = new UriBuilder(url) { Query = "", Fragment = "" }.Uri;
            var whole = Uri.UnescapeDataString(url.PathAndQuery);
            if (page.Scheme != "https" || !target.Scope.Allows(page) || ChangesState().IsMatch(whole) || MayWrite().IsMatch(whole))
            {
                return;
            }

            var query = QueryHelpers.ParseQuery(url.Query).Select(p => new KeyValuePair<string, string>(p.Key, p.Value.ToString())).ToList();
            foreach (var (name, _) in query)
            {
                // "https://app.acme.com/search?q" is the name of one parameter in the report, without its value
                var asset = $"{page.AbsoluteUri}?{Uri.EscapeDataString(name)}";
                if (name.Length > 0 && asset.Length <= MaxAssetLength && _parameters.Count < MaxParameters)
                {
                    _parameters.TryAdd(asset, new Parameter(page, name, query, foundOnPage));
                }
            }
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

        private void CheckHeaders(ScannedPage page)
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

        private void CheckCookies(ScannedPage page)
        {
            foreach (var cookie in page.Cookies)
            {
                var parts = cookie.Split(';', StringSplitOptions.TrimEntries);
                var name = parts[0].Split('=')[0];
                var attributes = parts.Skip(1).Select(p => p.Split('=')[0]).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var evidence = page.Evidence($"Set-Cookie: {string.Join("; ", parts.Skip(1).Prepend($"{name}=[hidden]"))}");

                if (!attributes.Contains("Secure"))
                {
                    AddCookie(Severity.Medium, $"Cookie \"{name}\" is missing the Secure attribute", page, evidence,
                        "The browser also sends this cookie over plain HTTP, where it can be read on the network.",
                        "Add the Secure attribute to the cookie.");
                }
                if (!attributes.Contains("HttpOnly"))
                {
                    AddCookie(Severity.Low, $"Cookie \"{name}\" is missing the HttpOnly attribute", page, evidence,
                        "Any script on the page can read this cookie, including a script an attacker managed to add.",
                        "Add the HttpOnly attribute, unless your own JavaScript has to read the cookie.");
                }
                if (!attributes.Contains("SameSite"))
                {
                    AddCookie(Severity.Low, $"Cookie \"{name}\" is missing the SameSite attribute", page, evidence,
                        "Some browsers send this cookie with requests that start on another website, which helps cross-site request forgery.",
                        "Add \"SameSite=Lax\", or \"Strict\" if no other site links into a signed-in page.");
                }
            }
        }

        // Most pages send the same cookie, so one page per host is enough. A page that had the problem last time is
        // always reported again: without it the problem would look fixed there.
        private void AddCookie(Severity severity, string title, ScannedPage page, string evidence, string impact, string fix)
        {
            var asset = page.Url.AbsoluteUri;
            if (_cookies.Add((page.Url.Host, title)) || target.Known.Contains((title, asset)))
            {
                Add(severity, title, asset, evidence, impact, fix);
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
            _tested.Add(plain.AbsoluteUri);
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
            if (page is null)
            {
                return;
            }

            _corsHosts.Add(WholeHost(url));
            if (page.Header("Access-Control-Allow-Origin") == origin
                && string.Equals(page.Header("Access-Control-Allow-Credentials"), "true", StringComparison.OrdinalIgnoreCase))
            {
                Add(Severity.High, CorsTitle, WholeHost(url),
                    page.Evidence($"(sent) Origin: {origin}", $"Access-Control-Allow-Origin: {origin}", "Access-Control-Allow-Credentials: true"),
                    "A malicious page can call your site with the visitor's own session and read the answer.",
                    "Compare the Origin header with a fixed list of your own sites before sending it back.");
            }
        }

        private async Task CheckExposedFilesAsync(Uri url, CancellationToken ct)
        {
            var git = new Uri(url, GitFile);
            if (await GetFileAsync(git, ct) is { } head && head.Status == 200 && head.Body.StartsWith("ref: refs/", StringComparison.Ordinal))
            {
                Add(Severity.High, "The Git folder is public", git.AbsoluteUri, head.Evidence(head.Body.Split('\n')[0]),
                    "Anyone can download the source code and its history, with any password that was ever committed.",
                    "Block /.git in the web server and deploy without it. Change any secret that was in the repository.");
            }

            var env = new Uri(url, EnvFile);
            if (await GetFileAsync(env, ct) is { } file && file.Status == 200 && !file.IsHtml && EnvLine().Matches(file.Body) is { Count: > 0 } lines)
            {
                // names only: the report must not become a second copy of the secrets
                var names = lines.Take(5).Select(m => $"{m.Groups[1].Value}=[hidden]").ToArray();
                Add(Severity.Critical, "The .env file is public", env.AbsoluteUri, file.Evidence(names),
                    "Anyone can read the passwords and keys of the application.",
                    "Remove the file from the public folder, then change every password and key in it.");
            }
        }

        /// <summary>
        /// Compares the normal answer with the answer to a changed value. A database error or raw HTML that only
        /// shows up in the second one comes from our value.
        /// </summary>
        private async Task CheckParameterAsync(string asset, Parameter parameter, CancellationToken ct)
        {
            var normal = await GetAsync(parameter.With(null), null, ct);
            if (normal is { Status: 404 or 410 })
            {
                _tested.Add(asset); // the page is gone, and the problem with it
                return;
            }
            if (normal is null or { Status: >= 400 })
            {
                return;
            }

            var value = parameter.Query.First(p => p.Key == parameter.Name).Value;
            var request = $"GET {parameter.Page.AbsolutePath}?{Uri.EscapeDataString(parameter.Name)}=";

            var quoted = await GetAsync(parameter.With(value + "'"), null, ct, isProbe: true);
            var error = quoted is null || SqlError().IsMatch(normal.Body) ? null : SqlError().Match(quoted.Body);
            if (error is { Success: true })
            {
                Add(Severity.Critical, $"SQL injection in the \"{parameter.Name}\" parameter", asset,
                    $"{request}[value]' HTTP/1.1\nHost: {parameter.Page.Host}\n\nHTTP {quoted!.Status}\nDatabase error in the page: {error.Value}",
                    "The value goes into a database query as it is. An attacker can read or change the data of the application.",
                    "Send the value to the database as a query parameter (prepared statement), never by joining strings. Show a general error page instead of the database error.");
            }

            var marker = $"plp{Guid.NewGuid().ToString("N")[..8]}<\"'>";
            var marked = await GetAsync(parameter.With(marker), null, ct, isProbe: true);
            if (marked is { IsHtml: true } && marked.Body.Contains(marker, StringComparison.Ordinal))
            {
                Add(Severity.High, $"Cross-site scripting (XSS) in the \"{parameter.Name}\" parameter", asset,
                    $"{request}{marker} HTTP/1.1\nHost: {parameter.Page.Host}\n\nHTTP {marked.Status}\nIn the page, not encoded: {marker}",
                    "The page repeats the value as HTML. A link made by an attacker can run a script in the browser of a signed-in user.",
                    "Encode the value for the place it is written to. Most template engines do it by default, so look for the spot that turns it off.");
            }

            if (quoted is not null && marked is not null && parameter.FoundOnPage)
            {
                _tested.Add(asset);
            }
        }

        private async Task<ScannedPage?> GetFileAsync(Uri url, CancellationToken ct)
        {
            if (!target.Scope.Allows(url))
            {
                return null;
            }

            var page = await GetAsync(url, null, ct);
            if (page is { Status: < 500 })
            {
                _tested.Add(url.AbsoluteUri);
            }
            return page;
        }

        private void Add(Severity severity, string title, string asset, string evidence, string impact, string fix)
        {
            title = title.Length > 255 ? title[..255] : title;
            asset = asset.Length > MaxAssetLength ? asset[..MaxAssetLength] : asset;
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

        /// <summary>Every request goes through here: the scope and the authorization are checked again and the speed limit applied.</summary>
        /// <param name="isProbe">A server error is then an answer to our value, not a sign that the site is in trouble.</param>
        private async Task<ScannedPage?> GetAsync(Uri url, string? origin, CancellationToken ct, bool isProbe = false)
        {
            if (!target.Scope.Allows(url))
            {
                throw new InvalidOperationException($"{url} is outside the scope.");
            }

            await Task.Delay(_limits.Delay, ct);
            if (clock.GetUtcNow().UtcDateTime >= target.AuthorizedUntil)
            {
                throw new ScanStoppedException("The scan stopped because the authorization ended while it was running.");
            }

            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            if (origin is not null)
            {
                request.Headers.Add("Origin", origin);
            }

            // HttpClient.Timeout ends with the headers. This one covers the body too, for a page that never finishes.
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(http.Timeout);

            ScannedPage page;
            try
            {
                using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
                page = await ScannedPage.ReadAsync(url, response, timeout.Token);
            }
            catch (Exception ex) when (ex is HttpRequestException or IOException || (ex is OperationCanceledException && !ct.IsCancellationRequested))
            {
                return null; // no answer from this page
            }

            if (isProbe)
            {
                return page;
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

    private sealed record Parameter(Uri Page, string Name, IReadOnlyList<KeyValuePair<string, string>> Query, bool FoundOnPage)
    {
        /// <summary>The address with this parameter changed and the others as the page had them.</summary>
        public Uri With(string? value) => new(QueryHelpers.AddQueryString(Page.AbsoluteUri, Query.Select(p =>
            new KeyValuePair<string, string?>(p.Key, p.Key == Name && value is not null ? value : p.Value))));
    }

    // A crawler must not follow a link that does something.
    [GeneratedRegex(@"log-?out|sign-?out|delete|remove|unsubscribe|cancel", RegexOptions.IgnoreCase)]
    private static partial Regex ChangesState();

    // And it must not try values on something that may save them, even with GET.
    [GeneratedRegex(@"(?<![a-z])(add|approve|book|buy|checkout|confirm|create|edit|order|pay|publish|save|send|submit|subscribe|update|vote)(?![a-z])", RegexOptions.IgnoreCase)]
    private static partial Regex MayWrite();

    // the first words of the errors of MySQL, PostgreSQL, SQL Server, Oracle and SQLite
    [GeneratedRegex(@"You have an error in your SQL syntax|unterminated quoted string at or near|syntax error at or near|Unclosed quotation mark after the character string|Incorrect syntax near|ORA-01756|ORA-00933|SQLITE_ERROR|SQLSTATE\[\w+\]|unrecognized token: ", RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 2000)]
    private static partial Regex SqlError();

    [GeneratedRegex(@"^([A-Z][A-Z0-9_]{2,60})=.+$", RegexOptions.Multiline, matchTimeoutMilliseconds: 2000)]
    private static partial Regex EnvLine();
}
