using Penloop.Domain.Common;
using Penloop.Domain.Findings;

namespace Penloop.Domain.Tests;

public class FindingRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("/users/42/orders", "/users/{id}/orders")]
    [InlineData("/Users/0190f5a2-7b1c-7cde-8f00-0123456789ab/Profile", "/users/{id}/profile")]
    [InlineData("/files/9f86d081884c7d659a2feaa0c55ad015", "/files/{id}")]
    [InlineData("/search?q=1#top", "/search")]
    [InlineData("https://shop.example.com/cart/7?x=1", "/cart/{id}")]
    [InlineData("", "/")]
    [InlineData("/api//v2/", "/api/v2")]
    public void Endpoints_are_normalized(string endpoint, string expected) =>
        Assert.Equal(expected, FindingFingerprint.NormalizeEndpoint(endpoint));

    [Fact]
    public void Same_place_and_test_give_the_same_fingerprint_whatever_the_ids_or_case()
    {
        var a = FindingFingerprint.Compute("Shop.Example.com", "/users/1/edit?tab=x", "Email", "dnc-inj-001");
        var b = FindingFingerprint.Compute("shop.example.com", "/users/2/edit", "email", "DNC-INJ-001");

        Assert.Equal(a, b);
        Assert.Equal(64, a.Length);
    }

    [Theory]
    [InlineData("api.example.com", "/users/{id}/edit", "email", "DNC-INJ-001")] // other host
    [InlineData("shop.example.com", "/users/{id}/view", "email", "DNC-INJ-001")] // other endpoint
    [InlineData("shop.example.com", "/users/{id}/edit", "name", "DNC-INJ-001")] // other parameter
    [InlineData("shop.example.com", "/users/{id}/edit", "email", "DNC-XSS-001")] // other test
    public void Anything_else_changes_the_fingerprint(string host, string endpoint, string parameter, string testId)
    {
        var baseline = FindingFingerprint.Compute("shop.example.com", "/users/1/edit", "email", "DNC-INJ-001");
        Assert.NotEqual(baseline, FindingFingerprint.Compute(host, endpoint, parameter, testId));
    }

    [Theory]
    [InlineData("Authorization: Bearer abc.def", "Authorization: ***MASKED***")]
    [InlineData("Cookie: session=123; theme=dark", "Cookie: ***MASKED***")]
    [InlineData("set-cookie: sid=1; HttpOnly", "set-cookie: ***MASKED***")]
    [InlineData("token is Bearer x9Yz-123_abc==", "token is Bearer ***MASKED***")]
    [InlineData("user=bob&password=hunter2&x=1", "user=bob&password=***MASKED***&x=1")]
    [InlineData("{\"api_key\": \"sk_live_123\"}", "{\"api_key\": \"***MASKED***\"}")]
    [InlineData("card 4111 1111 1111 1111 ok", "card ***MASKED*** ok")]
    [InlineData("mail ahmed.ali@example.com now", "mail ***MASKED***@example.com now")]
    [InlineData("user_password=hunter2&x=1", "user_password=***MASKED***&x=1")]
    [InlineData("{\"new_password\":\"hunter2\"}", "{\"new_password\":\"***MASKED***\"}")]
    [InlineData("aws_secret_access_key=wJalrXUtnFEMI/K7MDENG", "aws_secret_access_key=***MASKED***")]
    [InlineData("{\"password\": \"correct horse battery\"}", "{\"password\": \"***MASKED***\"}")]
    [InlineData("{\"Authorization\": \"Basic dXNlcjpwYXNz\"}", "{\"Authorization\": \"***MASKED***\"}")]
    public void Evidence_secrets_and_personal_data_are_masked(string input, string expected) =>
        Assert.Equal(expected, EvidenceMasker.Apply(input));

    [Theory]
    // JSON inside a JSON string, one and two levels deep, with an escaped quote in the value
    [InlineData(@"{""body"":""{\""password\"":\""hunter2222\"",\""x\"":1}""}", @"{""body"":""{\""password\"":\""***MASKED***\"",\""x\"":1}""}")]
    [InlineData(@"{""b"":""{\""password\"":\""hun\\\""ter 2222\""}""}", @"{""b"":""{\""password\"":\""***MASKED***\""}""}")]
    [InlineData(@"\\\""token\\\"":\\\""abc def\\\"" end", @"\\\""token\\\"":\\\""***MASKED***\\\"" end")]
    // single quotes
    [InlineData("password='my hunter2222' next", "password='***MASKED***' next")]
    [InlineData("{'password': 'my hunter2222', 'x': 1}", "{'password': '***MASKED***', 'x': 1}")]
    [InlineData("password='hunter'2222&x=1", "password='***MASKED***&x=1")]
    // no closing quote: hide too much rather than too little, but a payload's apostrophe costs one line only
    [InlineData("password=\"my hunter2222\nstill secret", "password=\"***MASKED***")]
    [InlineData("password=' OR 1=1--\nHost: shop.example.com", "password='***MASKED***\nHost: shop.example.com")]
    // values that end in an escaped backslash, and several fields in a row
    [InlineData(@"{""secret"":""a b\\"",""user"":""bob""}", @"{""secret"":""***MASKED***"",""user"":""bob""}")]
    [InlineData("token=a&secret=b&page=3", "token=***MASKED***&secret=***MASKED***&page=3")]
    [InlineData("password=&page=3", "password=&page=3")]
    // lists and objects
    [InlineData("{\"tokens\":[\"abc]1\",\"def\"],\"page\":3}", "{\"tokens\":***MASKED***,\"page\":3}")]
    [InlineData("{\"secret\": {\"id\":1,\"v\":[\"x y\"]}, \"page\":3}", "{\"secret\": ***MASKED***, \"page\":3}")]
    [InlineData(@"{""b"":""{\""tokens\"":[\""a b\"",\""c\""],\""x\"":1}""}", @"{""b"":""{\""tokens\"":***MASKED***,\""x\"":1}""}")]
    [InlineData("{\"tokens\":[\"abc\",\"def", "{\"tokens\":***MASKED***")]
    [InlineData("token[]=abc&password[$ne]=def&x=1", "token[]=***MASKED***&password[$ne]=***MASKED***&x=1")]
    // headers that don't start the line
    [InlineData("curl -H 'Authorization: Basic dXNlcjpwYXNz' https://x.test", "curl -H 'Authorization: ***MASKED***' https://x.test")]
    [InlineData("curl -H \"Cookie: sid=abc; csrf=def\" https://x.test", "curl -H \"Cookie: ***MASKED***\" https://x.test")]
    [InlineData("sent Authorization: Digest username=\"bob\", response=\"6629fae\"\nnext line", "sent Authorization: ***MASKED***\nnext line")]
    [InlineData("authorization=Basic dXNlcjpwYXNz&x=1", "authorization=***MASKED***&x=1")]
    // key names written with a hyphen
    [InlineData("curl -H 'X-Api-Key: hunter2222' https://x.test", "curl -H 'X-Api-Key: ***MASKED***' https://x.test")]
    [InlineData("curl -H \"X-Api-Key: hunter2222\" https://x.test", "curl -H \"X-Api-Key: ***MASKED***\" https://x.test")]
    [InlineData("{\"x-api-key\":\"hunter 2222\",\"page\":3}", "{\"x-api-key\":\"***MASKED***\",\"page\":3}")]
    [InlineData("curl -H 'X-Access-Key: hunter2222' https://x.test", "curl -H 'X-Access-Key: ***MASKED***' https://x.test")]
    [InlineData("curl -H \"X-Access-Key: hunter2222\" https://x.test", "curl -H \"X-Access-Key: ***MASKED***\" https://x.test")]
    [InlineData("{\"x-access-key\":\"hunter 2222\",\"page\":3}", "{\"x-access-key\":\"***MASKED***\",\"page\":3}")]
    [InlineData("curl -H 'Session-Id: hunter2222' https://x.test", "curl -H 'Session-Id: ***MASKED***' https://x.test")]
    [InlineData("curl -H \"Session-Id: hunter2222\" https://x.test", "curl -H \"Session-Id: ***MASKED***\" https://x.test")]
    [InlineData("{\"session-id\":\"hunter 2222\",\"page\":3}", "{\"session-id\":\"***MASKED***\",\"page\":3}")]
    [InlineData("GET /a?api-key=hunter2222&page=3", "GET /a?api-key=***MASKED***&page=3")]
    public void Quoted_secrets_are_masked_to_their_real_end(string input, string expected) =>
        Assert.Equal(expected, EvidenceMasker.Apply(input));

    [Fact]
    public void A_quoted_secret_cut_at_the_length_limit_leaves_nothing_behind()
    {
        var text = new string('x', 19_970) + "{\"password\":\"my hunter2222 long phrase\"}";
        var masked = EvidenceMasker.Apply(text, 20_000)!;

        Assert.DoesNotContain("my", masked);
        Assert.DoesNotContain("hunter", masked);
        Assert.EndsWith(EvidenceMasker.Truncated, masked);
    }

    [Fact]
    public void A_quoted_secret_of_any_length_is_masked()
    {
        var text = "{\"token\":\"" + new string('a', 9_000) + " tail\",\"page\":3}";
        Assert.Equal("{\"token\":\"***MASKED***\",\"page\":3}", EvidenceMasker.Apply(text));
    }

    [Theory]
    [InlineData("password=\"")]
    [InlineData("password='")]
    [InlineData("token:\\")]
    [InlineData("\\\"")]
    [InlineData("token ")]
    [InlineData("token:[")]
    [InlineData("tokens:[\"a\"],")]
    [InlineData("Cookie: ")]
    [InlineData("x-api-key: ")]
    [InlineData("api-key-")]
    [InlineData("token[")]
    public void Hostile_quotes_and_backslashes_are_masked_in_linear_time(string piece)
    {
        // as long as evidence gets: Evidence.Masked cuts every field to this before masking it
        var hostile = string.Concat(Enumerable.Repeat(piece, Evidence.FieldMaxLength / piece.Length));
        var timer = System.Diagnostics.Stopwatch.StartNew();
        var masked = EvidenceMasker.Apply(hostile);
        timer.Stop();

        Assert.NotEqual(EvidenceMasker.TimedOut, masked);
        Assert.True(timer.ElapsedMilliseconds < 500, $"took {timer.ElapsedMilliseconds} ms");
    }

    [Fact]
    public void Long_repetitive_input_is_masked_in_linear_time()
    {
        var hostile = string.Concat(Enumerable.Repeat("a.", 40_000)); // 80k chars, no @
        var timer = System.Diagnostics.Stopwatch.StartNew();
        var evidence = new Evidence(hostile, hostile, null, null, null).Masked();
        timer.Stop();

        Assert.True(timer.ElapsedMilliseconds < 300, $"took {timer.ElapsedMilliseconds} ms");
        Assert.EndsWith(EvidenceMasker.Truncated, evidence.Request);
        Assert.True(evidence.Request!.Length <= Evidence.FieldMaxLength + EvidenceMasker.Truncated.Length);
    }

    [Fact]
    public void A_secret_cut_at_the_length_limit_is_dropped_not_stored_half()
    {
        const string jwt = "eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxMjMifQ.c2lnbmF0dXJlLXZhbHVl";
        var text = new string('x', Evidence.FieldMaxLength - 30) + " " + jwt;
        var masked = new Evidence(text, null, null, null, null).Masked().Request!;

        Assert.DoesNotContain("eyJ", masked);
        Assert.EndsWith(EvidenceMasker.Truncated, masked);
    }

    [Fact]
    public void Jwt_anywhere_is_masked()
    {
        const string jwt = "eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxMjMifQ.c2lnbmF0dXJlLXZhbHVl";
        Assert.Equal("ref=***MASKED*** end", EvidenceMasker.Apply($"ref={jwt} end"));
    }

    [Fact]
    public void Plain_text_is_left_alone() =>
        Assert.Equal("GET /products/12 HTTP/1.1", EvidenceMasker.Apply("GET /products/12 HTTP/1.1"));

    [Theory]
    [InlineData(false, false, FindingStatus.New)]
    [InlineData(true, true, FindingStatus.Persistent)]
    [InlineData(false, true, FindingStatus.Regression)]
    public void Classify_against_the_project_history(bool inPrevious, bool seenBefore, FindingStatus expected) =>
        Assert.Equal(expected, FindingComparison.Classify(inPrevious, seenBefore));

    [Theory]
    [InlineData(false, true, FindingStatus.New)]
    [InlineData(true, false, FindingStatus.Fixed)]
    [InlineData(true, true, FindingStatus.Persistent)]
    public void Compare_two_scans(bool inOlder, bool inNewer, FindingStatus expected) =>
        Assert.Equal(expected, FindingComparison.CompareTwo(inOlder, inNewer));

    [Fact]
    public void Detected_finding_stores_masked_evidence_and_manual_ones_are_confirmed()
    {
        var finding = Finding.Discover(Guid.NewGuid(), Guid.NewGuid(), "dnc-inj-001", "Injection",
            "Shop.Example.com", "/users/5", "id", Guid.NewGuid(), Now);
        var evidence = new Evidence("Cookie: sid=1", null, "' OR 1=1--", null, null);

        var automated = ScanFinding.Detected(finding, Guid.NewGuid(), Severity.High, "SQL injection", null, null,
            null, "get", evidence, FindingSource.Automated, null, Now);
        var expertId = Guid.NewGuid();
        var manual = ScanFinding.Detected(finding, Guid.NewGuid(), Severity.High, "SQL injection", null, null,
            null, null, null, FindingSource.Manual, expertId, Now);

        Assert.Equal("DNC-INJ-001", finding.TestId);
        Assert.Equal("shop.example.com", finding.Asset);
        Assert.Equal("/users/{id}", finding.Endpoint);
        Assert.Equal("Cookie: ***MASKED***", automated.Evidence!.Request);
        Assert.Equal("GET", automated.HttpMethod);
        Assert.Equal(ValidationStatus.Pending, automated.ValidationStatus);
        Assert.Equal(ValidationStatus.Confirmed, manual.ValidationStatus);
        Assert.Equal(expertId, manual.ValidatedBy);
    }

    [Fact]
    public void Fixed_rows_cannot_be_validated()
    {
        var finding = Finding.Discover(Guid.NewGuid(), Guid.NewGuid(), "T1", "C", "a.com", "/", null, Guid.NewGuid(), Now);
        var previous = ScanFinding.Detected(finding, Guid.NewGuid(), Severity.Low, "x", null, null, null, null, null,
            FindingSource.Automated, null, Now);
        var gone = ScanFinding.FixedIn(Guid.NewGuid(), previous, Now);

        Assert.Equal(FindingStatus.Fixed, gone.Status);
        Assert.Throws<DomainRuleException>(() => gone.Validate(ValidationStatus.Confirmed, null, Guid.NewGuid(), Now));
    }

    [Fact]
    public void Clearing_a_false_positive_reports_it_was_reopened()
    {
        var finding = Finding.Discover(Guid.NewGuid(), Guid.NewGuid(), "T1", "C", "a.com", "/", null, Guid.NewGuid(), Now);

        Assert.False(finding.ClearFalsePositive());
        finding.MarkFalsePositive("Test data only", Guid.NewGuid(), Now);
        Assert.True(finding.IsFalsePositive);
        Assert.True(finding.ClearFalsePositive());
        Assert.Null(finding.FalsePositiveReason);
    }
}
