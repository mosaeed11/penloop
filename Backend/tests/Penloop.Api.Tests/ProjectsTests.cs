using System.Net;
using Penloop.Api.Features.Websites;
using Penloop.Domain.Projects;
using Penloop.Infrastructure.Common;

namespace Penloop.Api.Tests;

[Collection(ApiCollection.Name)]
public sealed class ProjectsTests(ApiFactory factory)
{
    [Fact]
    public async Task Create_project_starts_with_an_unverified_domain_and_verify_as_next_step()
    {
        var owner = await factory.NewClientAsync();

        var response = await owner.Client.PostJsonAsync("/api/v1/websites",
            new CreateProjectRequest("Shop", "https://Shop.Example.com/", "  main store  "));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var project = await response.ReadAsync<ProjectDetails>();
        Assert.Equal("shop.example.com", project.Domain.Hostname);
        Assert.Equal(DomainStatus.Unverified, project.Domain.Status);
        Assert.Equal(NextStep.VerifyDomain, project.NextStep);
        Assert.Equal("main store", project.Notes);
        Assert.Equal($"/api/v1/websites/{project.Id}", response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Same_domain_twice_in_one_organization_is_409()
    {
        var owner = await factory.NewClientAsync();
        await owner.Client.PostJsonAsync("/api/v1/websites", new CreateProjectRequest("A", "dup.example.com", null));

        var second = await owner.Client.PostJsonAsync("/api/v1/websites", new CreateProjectRequest("B", "DUP.example.com", null));

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal("domain_already_added", await second.ProblemCodeAsync());
    }

    [Theory]
    [InlineData("10.0.0.1")]
    [InlineData("localhost")]
    [InlineData("")]
    public async Task Invalid_domain_is_400(string domain)
    {
        var owner = await factory.NewClientAsync();
        var response = await owner.Client.PostJsonAsync("/api/v1/websites", new CreateProjectRequest("A", domain, null));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task List_is_paged_and_searchable()
    {
        var owner = await factory.NewClientAsync();
        for (var i = 1; i <= 3; i++)
        {
            await owner.Client.PostJsonAsync("/api/v1/websites", new CreateProjectRequest($"Site {i}", $"s{i}.paging.test", null));
        }

        var page = await (await owner.Client.GetAsync("/api/v1/websites?page=1&pageSize=2")).ReadAsync<PagedResult<ProjectListItem>>();
        Assert.Equal(3, page.Total);
        Assert.Equal(2, page.Items.Count);
        Assert.Equal("Site 3", page.Items[0].Name); // newest first

        var found = await (await owner.Client.GetAsync("/api/v1/websites?search=s2.paging")).ReadAsync<PagedResult<ProjectListItem>>();
        Assert.Equal("Site 2", Assert.Single(found.Items).Name);
    }

    [Fact]
    public async Task Patch_changes_name_and_clears_notes_with_empty_string()
    {
        var owner = await factory.NewClientAsync();
        var project = await (await owner.Client.PostJsonAsync("/api/v1/websites", new CreateProjectRequest("Old", "patch.example.test", "note"))).ReadAsync<ProjectDetails>();

        var updated = await (await owner.Client.PatchJsonAsync($"/api/v1/websites/{project.Id}", new UpdateProjectRequest("New", ""))).ReadAsync<ProjectDetails>();

        Assert.Equal("New", updated.Name);
        Assert.Null(updated.Notes);
    }

    [Fact]
    public async Task Another_organization_gets_404_on_every_project_endpoint()
    {
        var owner = await factory.NewClientAsync();
        var project = await (await owner.Client.PostJsonAsync("/api/v1/websites", new CreateProjectRequest("Private", "private.example.test", null))).ReadAsync<ProjectDetails>();
        var stranger = await factory.NewClientAsync("Other Org");

        Assert.Equal(HttpStatusCode.NotFound, (await stranger.Client.GetAsync($"/api/v1/websites/{project.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await stranger.Client.PatchJsonAsync($"/api/v1/websites/{project.Id}", new UpdateProjectRequest("Hacked", null))).StatusCode);

        var list = await (await stranger.Client.GetAsync("/api/v1/websites")).ReadAsync<PagedResult<ProjectListItem>>();
        Assert.DoesNotContain(list.Items, p => p.Id == project.Id);
        var dashboard = await (await stranger.Client.GetAsync("/api/v1/dashboard")).ReadAsync<DashboardResponse>();
        Assert.Equal(0, dashboard.Projects);
    }

    [Fact]
    public async Task Projects_need_a_signed_in_user()
    {
        var anonymous = factory.CreateHttpsClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/websites")).StatusCode);
    }
}
