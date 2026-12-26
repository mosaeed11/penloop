using Penloop.Domain.Authorizations;
using Penloop.Domain.Common;
using Penloop.Domain.Projects;

namespace Penloop.Domain.Tests;

public class DomainAndScopeTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("example.com", "example.com")]
    [InlineData("  Shop.Example.COM. ", "shop.example.com")]
    [InlineData("https://shop.example.com/path?x=1", "shop.example.com")]
    [InlineData("مثال.مصر", "xn--mgbh0fb.xn--wgbh1c")]
    public void Hostnames_are_normalized(string input, string expected)
    {
        Assert.True(Hostname.TryNormalize(input, out var host));
        Assert.Equal(expected, host);
    }

    [Theory]
    [InlineData("")]
    [InlineData("localhost")]
    [InlineData("192.168.1.10")]
    [InlineData("-bad.example.com")]
    [InlineData("exa mple.com")]
    [InlineData("under_score.example.com")]
    public void Bad_hostnames_are_rejected(string input) =>
        Assert.False(Hostname.TryNormalize(input, out _));

    [Theory]
    [InlineData("example.com", true)]
    [InlineData("api.example.com", true)]
    [InlineData("badexample.com", false)]
    [InlineData("example.com.evil.net", false)]
    public void IsWithin_matches_only_the_domain_and_its_subdomains(string host, bool expected) =>
        Assert.Equal(expected, Hostname.IsWithin(host, "example.com"));

    [Theory]
    [InlineData("api.example.com", "api.example.com")]
    [InlineData("*.Example.com", "*.example.com")]
    public void Scope_entries_inside_the_domain_are_accepted(string entry, string expected)
    {
        Assert.True(ScopeRules.TryNormalize(entry, "example.com", out var normalized));
        Assert.Equal(expected, normalized);
    }

    [Theory]
    [InlineData("other.com")]
    [InlineData("*.com")]
    [InlineData("example.com.evil.net")]
    public void Scope_entries_outside_the_verified_domain_are_rejected(string entry) =>
        Assert.False(ScopeRules.TryNormalize(entry, "example.com", out _));

    [Fact]
    public void Wildcard_covers_subdomains_but_not_the_root_and_exclusions_win()
    {
        string[] inScope = ["*.example.com"];
        string[] outOfScope = ["admin.example.com"];

        Assert.True(ScopeRules.IsAllowed("api.example.com", inScope, outOfScope));
        Assert.True(ScopeRules.IsAllowed("a.b.example.com", inScope, outOfScope));
        Assert.False(ScopeRules.IsAllowed("example.com", inScope, outOfScope));
        Assert.False(ScopeRules.IsAllowed("admin.example.com", inScope, outOfScope));
    }

    [Fact]
    public void Domain_verifies_only_after_a_token_was_issued()
    {
        var domain = ProjectDomain.Create(Guid.NewGuid(), Guid.NewGuid(), "example.com");

        Assert.Throws<DomainRuleException>(() => domain.RecordCheck(DomainCheckOutcome.Verified, Now));

        domain.IssueToken("abc", Now);
        domain.RecordCheck(DomainCheckOutcome.RecordNotFound, Now);
        Assert.False(domain.IsVerified);

        domain.RecordCheck(DomainCheckOutcome.Verified, Now.AddMinutes(1));
        Assert.True(domain.IsVerified);
        Assert.Equal(Now.AddMinutes(1), domain.VerifiedAt);
    }

    [Fact]
    public void Changing_the_hostname_drops_the_verification()
    {
        var domain = Verified();

        domain.ChangeHostname("other.com");

        Assert.False(domain.IsVerified);
        Assert.Null(domain.VerificationToken);
        Assert.Null(domain.VerifiedAt);
    }

    [Fact]
    public void Authorization_needs_a_verified_domain()
    {
        var domain = ProjectDomain.Create(Guid.NewGuid(), Guid.NewGuid(), "example.com");

        var error = Assert.Throws<DomainRuleException>(() => Sign(domain, Now.AddDays(1)));
        Assert.Equal("domain_not_verified", error.Code);
    }

    [Fact]
    public void Authorization_expiry_must_be_in_the_future()
    {
        var error = Assert.Throws<DomainRuleException>(() => Sign(Verified(), Now));
        Assert.Equal("authorization_expiry_in_past", error.Code);
    }

    [Fact]
    public void Authorization_is_active_until_it_expires_or_is_revoked()
    {
        var authorization = Sign(Verified(), Now.AddDays(1));

        Assert.True(authorization.IsActive(Now));
        Assert.False(authorization.IsActive(Now.AddDays(1)));

        authorization.Revoke(AuthorizationRevokeReason.DomainChanged, Now);
        authorization.Revoke(AuthorizationRevokeReason.RevokedByClient, Now.AddHours(1)); // first reason stays

        Assert.False(authorization.IsActive(Now));
        Assert.Equal(AuthorizationRevokeReason.DomainChanged, authorization.RevokedReason);
    }

    [Fact]
    public void Authorization_covers_only_its_scope()
    {
        var authorization = Sign(Verified(), Now.AddDays(1));

        Assert.True(authorization.Covers("shop.example.com"));
        Assert.False(authorization.Covers("admin.example.com"));
        Assert.False(authorization.Covers("evil.com"));
    }

    private static ProjectDomain Verified()
    {
        var domain = ProjectDomain.Create(Guid.NewGuid(), Guid.NewGuid(), "example.com");
        domain.IssueToken("abc", Now);
        domain.RecordCheck(DomainCheckOutcome.Verified, Now);
        return domain;
    }

    private static ScanAuthorization Sign(ProjectDomain domain, DateTimeOffset expiresAt) =>
        ScanAuthorization.Sign(domain, ["*.example.com"], ["admin.example.com"], TestProfile.Basic,
            "Weekdays only.", "v1", Guid.NewGuid(), "10.0.0.1", expiresAt, Now);
}
