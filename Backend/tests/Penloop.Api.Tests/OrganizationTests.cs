using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Penloop.Api.Features.Account;
using Penloop.Api.Features.Auth;
using Penloop.Domain.Organizations;
using Penloop.Infrastructure.Persistence;

namespace Penloop.Api.Tests;

[Collection(ApiCollection.Name)]
public sealed partial class OrganizationTests(ApiFactory factory)
{
    [Fact]
    public async Task An_invited_person_joins_with_the_invited_role_and_the_link_works_once()
    {
        var owner = await factory.NewClientAsync("Invite Co");
        var email = Accounts.NewEmail();

        var invitation = await (await owner.Client.PostJsonAsync("/api/v1/organization/members/invite", new InviteMemberRequest(email, OrgRole.Member)))
            .ReadAsync<InvitationView>();
        Assert.Equal(email, invitation.Email);
        Assert.Single(await (await owner.Client.GetAsync("/api/v1/organization/invitations")).ReadAsync<List<InvitationView>>(), i => i.Id == invitation.Id);

        var token = InvitationTokenSentTo(email);
        var anonymous = factory.CreateHttpsClient();
        var preview = await (await anonymous.PostJsonAsync("/api/v1/invitations/preview", new InvitationTokenRequest(token))).ReadAsync<InvitationPreview>();
        Assert.Equal("Invite Co", preview.Organization);
        Assert.Equal(OrgRole.Member, preview.Role);

        var legal = await anonymous.GetFromJsonAsync<LegalVersionResponse>("/api/v1/legal/current");
        var accepted = await (await anonymous.PostJsonAsync("/api/v1/invitations/accept",
            new AcceptInvitationRequest(token, "New Teammate", Accounts.Password, legal!.Version))).ReadAsync<AcceptInvitationResponse>();
        Assert.Equal(owner.OrgId, accepted.OrganizationId);

        // the same link can't make a second account
        var again = await anonymous.PostJsonAsync("/api/v1/invitations/accept", new AcceptInvitationRequest(token, "Someone Else", Accounts.Password, legal.Version));
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);

        var member = factory.CreateHttpsClient();
        await Accounts.SignInAsync(member, email, Accounts.Password);
        var account = await (await member.GetAsync("/api/v1/account/profile")).ReadAsync<AccountResponse>();
        Assert.Equal("Invite Co", account.OrganizationName);
        Assert.True(account.EmailConfirmed);

        var members = await (await member.GetAsync("/api/v1/organization/members")).ReadAsync<List<MemberView>>();
        Assert.Equal(2, members.Count);

        // a member is not a manager
        Assert.Equal(HttpStatusCode.Forbidden,
            (await member.PostJsonAsync("/api/v1/organization/members/invite", new InviteMemberRequest(Accounts.NewEmail(), OrgRole.Member))).StatusCode);
        Assert.Empty(await (await owner.Client.GetAsync("/api/v1/organization/invitations")).ReadAsync<List<InvitationView>>());
    }

    [Fact]
    public async Task Inviting_again_replaces_the_old_link_and_a_revoked_link_stops_working()
    {
        var owner = await factory.NewClientAsync();
        var email = Accounts.NewEmail();

        await owner.Client.PostJsonAsync("/api/v1/organization/members/invite", new InviteMemberRequest(email, OrgRole.Member));
        var firstToken = InvitationTokenSentTo(email);
        var second = await (await owner.Client.PostJsonAsync("/api/v1/organization/members/invite", new InviteMemberRequest(email, OrgRole.Admin)))
            .ReadAsync<InvitationView>();
        var secondToken = InvitationTokenSentTo(email);
        Assert.NotEqual(firstToken, secondToken);

        var anonymous = factory.CreateHttpsClient();
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.PostJsonAsync("/api/v1/invitations/preview", new InvitationTokenRequest(firstToken))).StatusCode);
        Assert.Equal(OrgRole.Admin, (await (await anonymous.PostJsonAsync("/api/v1/invitations/preview", new InvitationTokenRequest(secondToken))).ReadAsync<InvitationPreview>()).Role);

        Assert.Equal(HttpStatusCode.NoContent, (await owner.Client.DeleteAsync($"/api/v1/organization/invitations/{second.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.PostJsonAsync("/api/v1/invitations/preview", new InvitationTokenRequest(secondToken))).StatusCode);

        // nobody can be invited as owner, and someone with an account can't be invited
        Assert.Equal(HttpStatusCode.BadRequest,
            (await owner.Client.PostJsonAsync("/api/v1/organization/members/invite", new InviteMemberRequest(Accounts.NewEmail(), OrgRole.Owner))).StatusCode);
        var taken = await owner.Client.PostJsonAsync("/api/v1/organization/members/invite", new InviteMemberRequest(owner.Email, OrgRole.Member));
        Assert.Equal("email_registered", await taken.ProblemCodeAsync());
    }

    [Fact]
    public async Task Managers_change_roles_and_remove_members_but_the_owner_stays()
    {
        var owner = await factory.NewClientAsync();
        var teammate = await JoinAsync(owner, OrgRole.Member);

        var promoted = await (await owner.Client.PatchJsonAsync($"/api/v1/organization/members/{teammate.UserId}", new ChangeMemberRoleRequest(OrgRole.Admin)))
            .ReadAsync<MemberView>();
        Assert.Equal(OrgRole.Admin, promoted.Role);

        // the role is read on every request: the new admin can invite right away
        Assert.Equal(HttpStatusCode.OK,
            (await teammate.Client.PostJsonAsync("/api/v1/organization/members/invite", new InviteMemberRequest(Accounts.NewEmail(), OrgRole.Member))).StatusCode);

        // an admin can't touch the owner, and nobody changes their own role
        var ownerChange = await teammate.Client.PatchJsonAsync($"/api/v1/organization/members/{owner.UserId}", new ChangeMemberRoleRequest(OrgRole.Member));
        Assert.Equal("member_owner", await ownerChange.ProblemCodeAsync());
        Assert.Equal("cannot_remove_owner", await (await teammate.Client.DeleteAsync($"/api/v1/organization/members/{owner.UserId}")).ProblemCodeAsync());
        var self = await owner.Client.PatchJsonAsync($"/api/v1/organization/members/{owner.UserId}", new ChangeMemberRoleRequest(OrgRole.Admin));
        Assert.Equal("cannot_change_own_role", await self.ProblemCodeAsync());

        // removed: out of the organization and signed out
        Assert.Equal(HttpStatusCode.NoContent, (await owner.Client.DeleteAsync($"/api/v1/organization/members/{teammate.UserId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await teammate.Client.GetAsync("/api/v1/organization/members")).StatusCode);
        Assert.Single(await (await owner.Client.GetAsync("/api/v1/organization/members")).ReadAsync<List<MemberView>>());
    }

    [Fact]
    public async Task Another_organizations_members_are_out_of_reach()
    {
        var owner = await factory.NewClientAsync();
        var teammate = await JoinAsync(owner, OrgRole.Member);
        var stranger = await factory.NewClientAsync();

        Assert.Equal(HttpStatusCode.NotFound,
            (await stranger.Client.PatchJsonAsync($"/api/v1/organization/members/{teammate.UserId}", new ChangeMemberRoleRequest(OrgRole.Admin))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.Client.DeleteAsync($"/api/v1/organization/members/{teammate.UserId}")).StatusCode);
        Assert.DoesNotContain(await (await stranger.Client.GetAsync("/api/v1/organization/members")).ReadAsync<List<MemberView>>(), m => m.UserId == teammate.UserId);

        // a member can't remove someone else, but can leave
        var second = await JoinAsync(owner, OrgRole.Member);
        Assert.Equal(HttpStatusCode.Forbidden, (await teammate.Client.DeleteAsync($"/api/v1/organization/members/{second.UserId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await teammate.Client.DeleteAsync($"/api/v1/organization/members/{teammate.UserId}")).StatusCode);
    }

    [Fact]
    public async Task Email_confirmation_link_confirms_the_address_once()
    {
        var owner = await factory.NewClientAsync();
        Assert.False((await (await owner.Client.GetAsync("/api/v1/account/profile")).ReadAsync<AccountResponse>()).EmailConfirmed);

        Assert.Equal(HttpStatusCode.NoContent, (await owner.Client.PostAsync("/api/v1/account/email/confirmation", null)).StatusCode);
        var mail = factory.Emails.Sent.Last(m => m.To == owner.Email && m.Subject == "Confirm your email");
        var token = Uri.UnescapeDataString(EmailTokenPattern().Match(mail.Body).Groups[1].Value);

        var anonymous = factory.CreateHttpsClient();
        Assert.Equal(HttpStatusCode.BadRequest,
            (await anonymous.PostJsonAsync("/api/v1/auth/verify-email", new VerifyEmailRequest(owner.UserId, "not-the-token"))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await anonymous.PostJsonAsync("/api/v1/auth/verify-email", new VerifyEmailRequest(owner.UserId, token))).StatusCode);
        Assert.True((await (await owner.Client.GetAsync("/api/v1/account/profile")).ReadAsync<AccountResponse>()).EmailConfirmed);

        Assert.Equal("email_already_confirmed", await (await owner.Client.PostAsync("/api/v1/account/email/confirmation", null)).ProblemCodeAsync());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Someone_who_was_removed_or_left_can_join_an_organization_again(bool removed)
    {
        var owner = await factory.NewClientAsync();
        var person = await JoinAsync(owner, OrgRole.Member);
        var remover = removed ? owner.Client : person.Client;
        Assert.Equal(HttpStatusCode.NoContent, (await remover.DeleteAsync($"/api/v1/organization/members/{person.UserId}")).StatusCode);

        var next = await factory.NewClientAsync("Second Team");
        Assert.Equal(HttpStatusCode.OK,
            (await next.Client.PostJsonAsync("/api/v1/organization/members/invite", new InviteMemberRequest(person.Email, OrgRole.Admin))).StatusCode);
        var token = InvitationTokenSentTo(person.Email);
        var legal = (await owner.Client.GetFromJsonAsync<LegalVersionResponse>("/api/v1/legal/current"))!.Version;

        // the link alone can't take over the account: no new password, no membership
        var anonymous = factory.CreateHttpsClient();
        var takeover = await anonymous.PostJsonAsync("/api/v1/invitations/accept", new AcceptInvitationRequest(token, "Attacker", "An0ther-Passw0rd!", legal));
        Assert.Equal("email_registered", await takeover.ProblemCodeAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostJsonAsync("/api/v1/invitations/join", new JoinWithAccountRequest(token, legal))).StatusCode);

        // nor can another account use it, and the failed tries don't use it up
        var other = await JoinAsync(owner, OrgRole.Member);
        Assert.Equal("invitation_for_another_account",
            await (await other.Client.PostJsonAsync("/api/v1/invitations/join", new JoinWithAccountRequest(token, legal))).ProblemCodeAsync());

        await Accounts.SignInAsync(person.Client, person.Email, person.Password); // the old password still works
        var joined = await (await person.Client.PostJsonAsync("/api/v1/invitations/join", new JoinWithAccountRequest(token, legal))).ReadAsync<AcceptInvitationResponse>();
        Assert.Equal(next.OrgId, joined.OrganizationId);
        Assert.Equal(person.UserId, joined.UserId);
        Assert.Equal(HttpStatusCode.OK, (await person.Client.GetAsync("/api/v1/websites")).StatusCode);
        var members = await (await next.Client.GetAsync("/api/v1/organization/members")).ReadAsync<List<MemberView>>();
        Assert.Equal(OrgRole.Admin, members.Single(m => m.UserId == person.UserId).Role);

        Assert.Equal(HttpStatusCode.NotFound, (await person.Client.PostJsonAsync("/api/v1/invitations/join", new JoinWithAccountRequest(token, legal))).StatusCode);
        // in an organization again, so the invite is refused again
        Assert.Equal("email_registered",
            await (await owner.Client.PostJsonAsync("/api/v1/organization/members/invite", new InviteMemberRequest(person.Email, OrgRole.Member))).ProblemCodeAsync());
    }

    [Fact]
    public async Task Accepting_several_invitations_at_once_still_gives_one_organization()
    {
        var owner = await factory.NewClientAsync();
        var person = await JoinAsync(owner, OrgRole.Member);
        await owner.Client.DeleteAsync($"/api/v1/organization/members/{person.UserId}");
        await Accounts.SignInAsync(person.Client, person.Email, person.Password);
        var legal = (await owner.Client.GetFromJsonAsync<LegalVersionResponse>("/api/v1/legal/current"))!.Version;

        var tokens = new List<string>();
        for (var i = 0; i < 5; i++)
        {
            var team = await factory.NewClientAsync();
            await team.Client.PostJsonAsync("/api/v1/organization/members/invite", new InviteMemberRequest(person.Email, OrgRole.Member));
            tokens.Add(InvitationTokenSentTo(person.Email));
        }

        var answers = await Task.WhenAll(tokens.Select(t => person.Client.PostJsonAsync("/api/v1/invitations/join", new JoinWithAccountRequest(t, legal))));

        Assert.Single(answers, a => a.StatusCode == HttpStatusCode.OK);
        foreach (var refused in answers.Where(a => a.StatusCode != HttpStatusCode.OK))
        {
            Assert.Equal("already_in_organization", await refused.ProblemCodeAsync());
        }
        using var scope = factory.Services.CreateScope();
        Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<AppDbContext>().OrgMembers.CountAsync(m => m.UserId == person.UserId));
    }

    private async Task<SignedInUser> JoinAsync(SignedInUser owner, OrgRole role)
    {
        var email = Accounts.NewEmail();
        await owner.Client.PostJsonAsync("/api/v1/organization/members/invite", new InviteMemberRequest(email, role));
        var client = factory.CreateHttpsClient();
        var legal = await client.GetFromJsonAsync<LegalVersionResponse>("/api/v1/legal/current");
        var accepted = await (await client.PostJsonAsync("/api/v1/invitations/accept",
            new AcceptInvitationRequest(InvitationTokenSentTo(email), "Teammate", Accounts.Password, legal!.Version))).ReadAsync<AcceptInvitationResponse>();
        await Accounts.SignInAsync(client, email, Accounts.Password);
        return new SignedInUser(client, accepted.UserId, email, Accounts.Password, accepted.OrganizationId);
    }

    private string InvitationTokenSentTo(string email)
    {
        var mail = factory.Emails.Sent.Last(m => m.To == email);
        return Uri.UnescapeDataString(JoinTokenPattern().Match(mail.Body).Groups[1].Value);
    }

    [GeneratedRegex("join\\?token=([^\"&]+)")]
    private static partial Regex JoinTokenPattern();

    [GeneratedRegex("verify-email\\?uid=[^&]+&token=([^\"&]+)")]
    private static partial Regex EmailTokenPattern();
}
