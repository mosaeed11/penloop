using FluentValidation;
using Penloop.Api.Common;
using Penloop.Domain.Accounts;
using Penloop.Domain.Organizations;
using Penloop.Infrastructure.Common;

namespace Penloop.Api.Features.Account;

public sealed record MemberView(Guid UserId, string FullName, string Email, OrgRole Role, DateTimeOffset JoinedAt, bool IsYou);

public sealed record InvitationView(Guid Id, string Email, OrgRole Role, string InvitedBy, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt);

/// <summary>Role: admin or member. An organization has one owner, the person who created it.</summary>
public sealed record InviteMemberRequest(string Email, OrgRole Role);

public sealed record ChangeMemberRoleRequest(OrgRole Role);

/// <summary>What the "join" page shows before the person signs up. Found by the token in the link.</summary>
public sealed record InvitationPreview(string Organization, string Email, OrgRole Role, DateTimeOffset ExpiresAt);

public sealed record InvitationTokenRequest(string Token);

public sealed record AcceptInvitationRequest(string Token, string FullName, string Password, string LegalVersion);

/// <summary>For someone who already has an account and is signed in to it.</summary>
public sealed record JoinWithAccountRequest(string Token, string LegalVersion);

public sealed record AcceptInvitationResponse(Guid UserId, Guid OrganizationId);

public interface IOrganizationService
{
    Task<IReadOnlyList<MemberView>> MembersAsync(CancellationToken ct);
    Task<IReadOnlyList<InvitationView>> InvitationsAsync(CancellationToken ct);
    Task<Result<InvitationView>> InviteAsync(InviteMemberRequest request, CancellationToken ct);
    Task<Result> RevokeInvitationAsync(Guid invitationId, CancellationToken ct);
    Task<Result<MemberView>> ChangeRoleAsync(Guid userId, ChangeMemberRoleRequest request, CancellationToken ct);
    Task<Result> RemoveMemberAsync(Guid userId, CancellationToken ct);

    Task<Result<InvitationPreview>> PreviewAsync(string token, CancellationToken ct);
    Task<Result<AcceptInvitationResponse>> AcceptAsync(AcceptInvitationRequest request, string? ipAddress, CancellationToken ct);
    Task<Result<AcceptInvitationResponse>> JoinWithAccountAsync(JoinWithAccountRequest request, CancellationToken ct);
}

public sealed class InviteMemberRequestValidator : AbstractValidator<InviteMemberRequest>
{
    public InviteMemberRequestValidator()
    {
        RuleFor(r => r.Email).NotEmpty().DeliverableEmail().MaximumLength(256);
        RuleFor(r => r.Role).IsInEnum().NotEqual(OrgRole.Owner).WithMessage("Invite as admin or member.");
    }
}

public sealed class ChangeMemberRoleRequestValidator : AbstractValidator<ChangeMemberRoleRequest>
{
    public ChangeMemberRoleRequestValidator() =>
        RuleFor(r => r.Role).IsInEnum().NotEqual(OrgRole.Owner).WithMessage("Choose admin or member.");
}

public sealed class InvitationTokenRequestValidator : AbstractValidator<InvitationTokenRequest>
{
    public InvitationTokenRequestValidator() => RuleFor(r => r.Token).NotEmpty().MaximumLength(200);
}

public sealed class AcceptInvitationRequestValidator : AbstractValidator<AcceptInvitationRequest>
{
    public AcceptInvitationRequestValidator()
    {
        RuleFor(r => r.Token).NotEmpty().MaximumLength(200);
        RuleFor(r => r.FullName).NotEmpty().MaximumLength(200);
        RuleFor(r => r.Password).NotEmpty().MaximumLength(128); // strength rules: Identity, as at sign-up
        RuleFor(r => r.LegalVersion).NotEmpty().MaximumLength(20);
    }
}

public sealed class JoinWithAccountRequestValidator : AbstractValidator<JoinWithAccountRequest>
{
    public JoinWithAccountRequestValidator()
    {
        RuleFor(r => r.Token).NotEmpty().MaximumLength(200);
        RuleFor(r => r.LegalVersion).NotEmpty().MaximumLength(20);
    }
}
