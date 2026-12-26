using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Penloop.Infrastructure.Persistence;

namespace Penloop.Api.Tests;

/// <summary>The API contract in ARCHITECTURE.md, and the sign-up and login forms as the website sends them.</summary>
[Collection(ApiCollection.Name)]
public sealed class ContractTests(ApiFactory factory)
{
    // In the contract but not built yet: /billing/*, /findings/{id}/retest, /scans/{id}/report and /report/json.
    [Theory]
    [InlineData("POST", "auth/register")]
    [InlineData("POST", "auth/login")]
    [InlineData("POST", "auth/refresh")]
    [InlineData("POST", "auth/logout")]
    [InlineData("GET", "websites")]
    [InlineData("POST", "websites")]
    [InlineData("GET", "websites/{id}")]
    [InlineData("POST", "websites/{id}/verify-dns")]
    [InlineData("PUT", "websites/{id}/scope")]
    [InlineData("POST", "websites/{id}/scans")]
    [InlineData("GET", "websites/{id}/scans")]
    [InlineData("GET", "scans/{id}")]
    [InlineData("POST", "scans/{id}/cancel")]
    [InlineData("GET", "scans/{id}/findings")]
    [InlineData("GET", "findings/{id}")]
    [InlineData("GET", "scans/{id}/compare")]
    [InlineData("GET", "scans/{id}/report/pdf")]
    [InlineData("POST", "scans/{id}/expert-review")]
    [InlineData("GET", "expert-reviews")]
    [InlineData("GET", "account/profile")]
    [InlineData("PUT", "account/profile")]
    [InlineData("POST", "account/2fa/configure")]
    [InlineData("GET", "account/sessions")]
    [InlineData("DELETE", "account/sessions/{id}")]
    [InlineData("GET", "organization/members")]
    [InlineData("POST", "organization/members/invite")]
    public void Agreed_route_exists(string method, string path)
    {
        var routes = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods.Contains(method) == true)
            .Select(e => e.RoutePattern.RawText!.Trim('/').Replace(":guid", ""));

        Assert.Contains($"api/v1/{path}", routes);
    }

    [Fact]
    public async Task Sign_up_without_a_terms_version_records_the_current_one()
    {
        var client = factory.CreateHttpsClient();
        var email = Accounts.NewEmail();

        var registered = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { fullName = "Sarah Jenkins", email, organizationName = "Acme Corp", password = Accounts.Password });
        Assert.Equal(HttpStatusCode.Created, registered.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var userId = await db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync();
        var accepted = await db.UserLegalAcceptances.Where(a => a.UserId == userId).Select(a => a.LegalVersionId).SingleAsync();
        Assert.Equal(await db.LegalVersions.OrderByDescending(v => v.PublishedAt).Select(v => v.Id).FirstAsync(), accepted);

        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = Accounts.Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Fact]
    public async Task Sign_up_with_an_old_terms_version_is_still_refused()
    {
        var response = await factory.CreateHttpsClient().PostAsJsonAsync("/api/v1/auth/register",
            new { fullName = "Sarah", email = Accounts.NewEmail(), organizationName = "Acme", password = Accounts.Password, legalVersion = "old" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Errors_carry_a_message_the_forms_can_show()
    {
        var owner = await factory.NewClientAsync();
        var client = factory.CreateHttpsClient();

        var wrong = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = owner.Email, password = "not the password" });
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal("Email or password is incorrect.", await MessageAsync(wrong));

        var taken = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { fullName = "Sarah", email = owner.Email, organizationName = "Acme", password = Accounts.Password });
        Assert.Equal("This email is already registered.", await MessageAsync(taken));

        // Identity's own rule, reported per field: the message is the rule that failed, not "validation errors occurred"
        var weak = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { fullName = "Sarah", email = Accounts.NewEmail(), organizationName = "Acme", password = "alllowercase" });
        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);
        Assert.StartsWith("Passwords must have", await MessageAsync(weak));

        var missing = await owner.Client.GetAsync($"/api/v1/websites/{Guid.NewGuid()}");
        Assert.Equal("Project was not found.", await MessageAsync(missing));
    }

    private static async Task<string?> MessageAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("message").GetString();
}
