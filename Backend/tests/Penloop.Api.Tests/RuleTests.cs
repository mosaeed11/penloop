using System.Net;
using System.Text;
using Microsoft.Extensions.Options;
using Penloop.Domain.Entities;
using Penloop.Domain.Enums;
using Penloop.Domain.Rules;
using Penloop.Infrastructure.Security;
using Penloop.Infrastructure.Services;

namespace Penloop.Api.Tests;

public class ScopeTests
{
    [Theory]
    [InlineData("https://app.acme.com/", true)]
    [InlineData("https://app.acme.com/shop/item", true)]
    [InlineData("https://app.acme.com/billing", false)]
    [InlineData("https://app.acme.com/billing/cards", false)]
    [InlineData("https://app.acme.com/BILLING/cards", false)]
    [InlineData("https://app.acme.com/%62illing/cards", false)]
    [InlineData("https://app.acme.com/shop/../billing/cards", false)]
    [InlineData("https://app.acme.com//billing/cards", false)]
    [InlineData("https://app.acme.com/shop%2F..%2Fbilling/cards", false)]
    [InlineData("https://app.acme.com/%2562illing/cards", false)]
    [InlineData("https://app.acme.com/shop/%5C../billing", false)]
    [InlineData("https://app.acme.com/reset", false)]
    [InlineData("https://app.acme.com/reset/", false)]
    [InlineData("https://app.acme.com/reset-help", true)]
    [InlineData("https://app.acme.com:8443/", false)]
    [InlineData("https://api.acme.com/", false)]
    [InlineData("https://app.acme.com.evil.com/", false)]
    [InlineData("ftp://app.acme.com/", false)]
    public void An_exclusion_always_wins(string url, bool allowed)
    {
        var rules = new ScopeRules("app.acme.com", ["https://app.acme.com/*"], ["/billing/*", "/reset"]);
        Assert.Equal(allowed, rules.Allows(new Uri(url)));
    }

    [Theory]
    [InlineData("https://app.acme.com/*", true)]
    [InlineData("https://sub.app.acme.com/v1/*", true)]
    [InlineData("/login", true)]
    [InlineData("https://acme.com/*", false)] // the parent was never verified
    [InlineData("https://evil.com/*", false)]
    [InlineData("https://app.acme.com@evil.com/*", false)]
    [InlineData("https://*.acme.com/", false)]
    [InlineData("https://app.acme.com/*/edit", false)]
    [InlineData("https://app.acme.com:8080/*", false)]
    [InlineData("Destructive load testing", false)]
    [InlineData("/a\n/b", false)]
    [InlineData("", false)]
    public void A_scope_line_stays_inside_the_verified_domain(string line, bool valid) =>
        Assert.Equal(valid, ScopePattern.TryParse(line, "app.acme.com", out _));

    [Theory]
    [InlineData("https://App.Acme.com/login", "app.acme.com")]
    [InlineData(" app.acme.com. ", "app.acme.com")]
    [InlineData("localhost", null)]
    [InlineData("10.0.0.1", null)]
    [InlineData("a b.com", null)]
    [InlineData("-bad.com", null)]
    public void A_domain_has_one_form(string input, string? expected) =>
        Assert.Equal(expected, Hostname.TryNormalize(input, out var host) ? host : null);
}

public class PublicNetworkTests
{
    [Theory]
    [InlineData("8.8.8.8", true)]
    [InlineData("2606:4700:4700::1111", true)]
    [InlineData("127.0.0.1", false)]
    [InlineData("10.1.2.3", false)]
    [InlineData("172.20.0.5", false)]
    [InlineData("192.168.1.1", false)]
    [InlineData("169.254.169.254", false)]
    [InlineData("100.64.0.1", false)]
    [InlineData("0.0.0.0", false)]
    [InlineData("::1", false)]
    [InlineData("fd00::1", false)]
    [InlineData("fe80::1", false)]
    [InlineData("::ffff:127.0.0.1", false)]
    [InlineData("64:ff9b::7f00:1", false)]
    public void Only_public_addresses_are_scanned(string address, bool allowed) =>
        Assert.Equal(allowed, PublicNetwork.IsPublic(IPAddress.Parse(address)));
}

public class LifecycleTests
{
    private static readonly DateTime Now = new(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private const string Asset = "https://a.com/*";

    private static Finding Row(string title, FindingLifecycleState state = FindingLifecycleState.New, int firstSeen = 1) => new()
    {
        Title = title, AffectedAsset = Asset, ImpactSummary = "", SuggestedFix = "", LifecycleState = state, FirstSeenCycle = firstSeen
    };

    private static Dictionary<string, FindingLifecycleState> Run(IEnumerable<Finding> found, IEnumerable<Finding> latest, bool tested = true) =>
        FindingLifecycle.Apply(new SecurityScan { CycleNumber = 5 }, found, latest, tested ? latest.Select(f => f.Key).ToHashSet() : [], Now)
            .ToDictionary(f => f.Title, f => f.LifecycleState);

    [Fact]
    public void Each_case_gets_its_state()
    {
        var states = Run(
            [Row("first time"), Row("again"), Row("came back")],
            [Row("again"), Row("came back", FindingLifecycleState.VerifiedClean), Row("gone"), Row("long gone", FindingLifecycleState.VerifiedClean)]);

        Assert.Equal(new Dictionary<string, FindingLifecycleState>
        {
            ["first time"] = FindingLifecycleState.New,
            ["again"] = FindingLifecycleState.StillOpen,
            ["came back"] = FindingLifecycleState.Regression,
            ["gone"] = FindingLifecycleState.VerifiedClean
        }, states);
    }

    [Fact]
    public void A_page_that_was_not_reached_is_not_called_fixed() =>
        Assert.Equal(FindingLifecycleState.StillOpen, Run([], [Row("unknown")], tested: false)["unknown"]);

    [Fact]
    public void The_first_cycle_is_kept()
    {
        var rows = FindingLifecycle.Apply(new SecurityScan { CycleNumber = 5 }, [Row("old", firstSeen: 0), Row("new")], [Row("old", firstSeen: 2)], new HashSet<(string, string)>(), Now);
        Assert.Equal(2, rows.Single(r => r.Title == "old").FirstSeenCycle);
        Assert.Equal(5, rows.Single(r => r.Title == "new").FirstSeenCycle);
    }
}

public class TwoFactorTests
{
    [Theory] // the test values of RFC 6238, last 6 digits
    [InlineData(59, "287082")]
    [InlineData(1111111109, "081804")]
    [InlineData(1234567890, "005924")]
    [InlineData(20000000000, "353130")]
    public void Codes_match_the_standard(long time, string code) =>
        Assert.Equal(code, TwoFactorService.Code(Encoding.ASCII.GetBytes("12345678901234567890"), time / 30));

    [Fact]
    public void Secrets_are_encrypted_and_tampering_is_noticed()
    {
        var protector = new SecretProtector(Options.Create(new EncryptionOptions { Key = Convert.ToBase64String(new byte[32]) }));
        var secret = protector.Protect("JBSWY3DPEHPK3PXP");
        Assert.NotEqual(secret, protector.Protect("JBSWY3DPEHPK3PXP"));
        Assert.Equal("JBSWY3DPEHPK3PXP", protector.Unprotect(secret));

        var bytes = Convert.FromBase64String(secret);
        bytes[^1] ^= 1;
        Assert.ThrowsAny<System.Security.Cryptography.CryptographicException>(() => protector.Unprotect(Convert.ToBase64String(bytes)));
    }
}
