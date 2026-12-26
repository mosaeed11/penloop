using System.Text;
using System.Text.RegularExpressions;

namespace Penloop.Domain.Findings;

/// <summary>
/// Hides secrets and personal data in evidence before it is stored. Only the masked copy is kept,
/// so no API response, report or expert screen can ever leak the real values.
/// (Keeping an encrypted raw copy for experts is TBD with the team.)
/// </summary>
/// <remarks>
/// Evidence comes from scanned sites, so it is untrusted input. Every pattern is bounded and has a
/// timeout; if masking can't finish, the whole field is replaced. Failing open would store the secret.
/// </remarks>
public static partial class EvidenceMasker
{
    public const string Mask = "***MASKED***";
    public const string Truncated = " [truncated]";
    public const string TimedOut = Mask + " [evidence could not be checked in time]";
    private const int TimeoutMs = 250;

    // characters that end a token; a cut is moved back to one of these
    private static readonly char[] Boundaries = [' ', '\n', '\r', '\t', '&', ',', ';', '"', '\''];

    /// <summary>Masks the whole text. Use <see cref="Apply(string?, int)"/> for anything that may be long.</summary>
    public static string? Apply(string? text) => Apply(text, int.MaxValue);

    /// <summary>
    /// Cuts the text to <paramref name="maxLength"/> before masking, so the work stays bounded, then masks.
    /// The cut is moved back to the last token boundary: half a secret at the cut could slip past the patterns.
    /// </summary>
    public static string? Apply(string? text, int maxLength)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text;
        }

        var truncated = false;
        if (text.Length > maxLength)
        {
            var cut = text[..maxLength];
            var boundary = cut.LastIndexOfAny(Boundaries);
            text = boundary > 0 ? cut[..boundary] : "";
            truncated = true;
        }

        try
        {
            var masked = SecretHeader().Replace(text, m => m.Groups["name"].Value + ": " + Mask);
            masked = BearerToken().Replace(masked, "Bearer " + Mask);
            masked = Jwt().Replace(masked, Mask);
            masked = MaskFields(masked);
            masked = CardNumber().Replace(masked, Mask);
            masked = Email().Replace(masked, m => Mask + "@" + m.Groups["domain"].Value);
            return truncated ? masked + Truncated : masked;
        }
        catch (RegexMatchTimeoutException)
        {
            return TimedOut;
        }
    }

    /// <summary>
    /// Masks the value after every secret-looking key. The value's end is found by walking the text, not by the
    /// pattern: a value can be longer than any bound a pattern would need, and one that is cut off has no closing
    /// quote. The search goes on after each value, so the text is walked once.
    /// </summary>
    private static string MaskFields(string text)
    {
        var match = SecretKey().Match(text);
        if (!match.Success)
        {
            return text;
        }

        var result = new StringBuilder(text.Length);
        var copied = 0;
        while (match.Success)
        {
            var valueStart = match.Index + match.Length;
            var (contentStart, contentEnd) = FindValue(text, valueStart, isHeader: match.Groups["header"].Success);
            var next = valueStart;
            if (contentEnd > contentStart || contentStart > valueStart)
            {
                result.Append(text, copied, contentStart - copied).Append(Mask);
                copied = next = contentEnd;
            }
            match = SecretKey().Match(text, next);
        }
        return result.Append(text, copied, text.Length - copied).ToString();
    }

    /// <summary>Where the secret starts and ends; an opening quote stays outside, and so does the closing one.</summary>
    private static (int Start, int End) FindValue(string text, int start, bool isHeader)
    {
        if (start < text.Length && text[start] is '[' or '{')
        {
            return (start, EndOfBrackets(text, start)); // "tokens": ["a", "b"]
        }

        // JSON inside a JSON string has its quotes escaped: \"value\" , one level deeper \\\"value\\\"
        var quoteAt = start;
        while (quoteAt < text.Length && text[quoteAt] == '\\') quoteAt++;
        if (quoteAt == text.Length || text[quoteAt] is not ('"' or '\''))
        {
            return (start, isHeader ? EndOfHeaderValue(text, start) : EndOfCredential(text, start));
        }

        var level = quoteAt - start;
        var (end, close) = EndOfQuoted(text, quoteAt, level);
        // 'hunter'2222: the quote was part of the value
        return close + 1 < text.Length && close > end - 1 && char.IsLetterOrDigit(text[close + 1]) && text[close] == text[quoteAt]
            ? (quoteAt + 1, EndOfBareValue(text, close + 1))
            : (quoteAt + 1, end);
    }

    /// <summary>
    /// End: where the content stops. Close: the closing quote, or the same as End when there is none.
    /// </summary>
    private static (int End, int Close) EndOfQuoted(string text, int quoteAt, int level)
    {
        var quote = text[quoteAt];
        var backslashes = 0;
        for (var i = quoteAt + 1; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '\\')
            {
                backslashes++;
                continue;
            }
            if (c == quote && ClosesQuote(backslashes, level))
            {
                return (i - Math.Min(backslashes, level), i);
            }
            if (quote == '\'' && c is '\r' or '\n')
            {
                // a lone apostrophe is common in payloads (' OR 1=1--): give up its line, not the rest of the evidence
                return (i, i);
            }
            backslashes = 0;
        }
        return (text.Length, text.Length); // never closed (cut off): all of it could be the secret
    }

    /// <summary>
    /// Inside a string opened by <paramref name="level"/> backslashes and a quote, is a quote after this many
    /// backslashes the end? Fewer means an outer string ended; the other counts are escaped quotes in the value.
    /// </summary>
    private static bool ClosesQuote(int backslashes, int level) =>
        backslashes < level || (backslashes - level) % (2 * (level + 1)) == 0;

    /// <summary>Past the bracket that closes the list or object; brackets inside its strings don't count.</summary>
    private static int EndOfBrackets(string text, int start)
    {
        var depth = 0;
        var backslashes = 0;
        for (var i = start; i < text.Length; i++)
        {
            switch (text[i])
            {
                case '\\':
                    backslashes++;
                    continue;
                case '[' or '{':
                    depth++;
                    break;
                case ']' or '}':
                    if (--depth == 0)
                    {
                        return i + 1;
                    }
                    break;
                case '"' or '\'':
                    i = EndOfQuoted(text, i, backslashes).Close;
                    break;
            }
            backslashes = 0;
        }
        return text.Length;
    }

    /// <summary>
    /// A header in the middle of a line (curl -H 'Cookie: a=1; b=2'): up to the quote around it or the end of the line.
    /// Digest puts quotes inside its value, so it always takes the line.
    /// </summary>
    private static int EndOfHeaderValue(string text, int start)
    {
        var digest = string.Compare(text, start, "Digest ", 0, 7, StringComparison.OrdinalIgnoreCase) == 0;
        var end = start;
        while (end < text.Length && text[end] is not ('\r' or '\n') && (digest || text[end] is not ('"' or '\''))) end++;
        return end;
    }

    /// <summary>One word, or two when the first only names the scheme: authorization=Basic dXNlcjpwYXNz</summary>
    private static int EndOfCredential(string text, int start)
    {
        var end = EndOfBareValue(text, start);
        return end + 1 < text.Length && text[end] == ' '
               && text.AsSpan(start, end - start) is var word
               && (word.Equals("basic", StringComparison.OrdinalIgnoreCase) || word.Equals("bearer", StringComparison.OrdinalIgnoreCase)
                   || word.Equals("negotiate", StringComparison.OrdinalIgnoreCase))
            ? EndOfBareValue(text, end + 1)
            : end;
    }

    private static int EndOfBareValue(string text, int start)
    {
        var end = start;
        while (end < text.Length && text[end] is not ('"' or '&' or ',' or ';' or '}') && !char.IsWhiteSpace(text[end])) end++;
        return end;
    }

    // whole header lines whose value is a credential
    [GeneratedRegex(@"(?im)^(?<name>authorization|proxy-authorization|cookie|set-cookie|x-api-key|x-auth-token|x-csrf-token)\s*:\s*.+$", RegexOptions.None, TimeoutMs)]
    private static partial Regex SecretHeader();

    [GeneratedRegex(@"(?i)\bbearer\s+[A-Za-z0-9\-._~+/]+=*", RegexOptions.None, TimeoutMs)]
    private static partial Regex BearerToken();

    [GeneratedRegex(@"\beyJ[A-Za-z0-9_-]{5,}\.[A-Za-z0-9_-]{5,}\.[A-Za-z0-9_-]{5,}", RegexOptions.None, TimeoutMs)]
    private static partial Regex Jwt();

    // password=..., "new_password": "...", aws_secret_access_key=..., "Authorization": "Basic ..."
    // in query strings, forms and JSON. The key may have a prefix or suffix (user_password, client_secret).
    // Only the key and its separator; MaskFields finds the end of the value.
    [GeneratedRegex(
        @"(?i)(?<![A-Za-z0-9_-])[A-Za-z0-9_-]{0,40}(?:password|passwd|pwd|secret|token|api[_-]?key|access[_-]?key|session[_-]?id|authorization|cookie)[A-Za-z0-9_-]{0,40}" +
        // token[]=..., password[$ne]=..., and the closing quote of a JSON key; "header" is a credential header written name: value
        @"(?:\[[^\]\r\n]{0,40}\])?(?:(?<=authorization|cookie|api-key|access-key|session-id)(?<header>[ \t]*:[ \t]*)|(?:\\*[""'])?\s*[:=]\s*)",
        RegexOptions.None, TimeoutMs)]
    private static partial Regex SecretKey();

    // 13–19 digit card numbers, with optional spaces or dashes
    [GeneratedRegex(@"\b(?:\d[ -]?){12,18}\d\b", RegexOptions.None, TimeoutMs)]
    private static partial Regex CardNumber();

    // keep the domain (useful for triage), hide the person. The local part only starts where a run of
    // address characters starts, and is bounded: otherwise "a.a.a.a..." is retried from every position.
    [GeneratedRegex(@"(?<![A-Za-z0-9._%+-])[A-Za-z0-9._%+-]{1,64}@(?<domain>[A-Za-z0-9-]{1,63}(?:\.[A-Za-z0-9-]{1,63}){0,8}\.[A-Za-z]{2,24})\b", RegexOptions.None, TimeoutMs)]
    private static partial Regex Email();
}
