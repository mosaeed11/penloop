using System.ComponentModel.DataAnnotations;
using Penloop.Domain.Enums;

namespace Penloop.Api.Features.Account;

/// <param name="OrganizationName">Only the owner can change it. Leave it out to keep it.</param>
public sealed record UpdateProfileRequest(
    [Required, StringLength(150)] string FullName,
    [StringLength(150, MinimumLength = 1)] string? OrganizationName = null);

/// <summary>A code of the authenticator app. Turning 2FA off also accepts a recovery code.</summary>
public sealed record TwoFactorCodeRequest([Required, StringLength(40)] string Code);

public sealed record ProfileResponse(
    Guid Id, string FullName, string Email, UserRole Role, bool TwoFactorEnabled, int RecoveryCodesLeft, OrganizationResponse Organization);

public sealed record OrganizationResponse(Guid Id, string Name, PlanTier PlanTier, BillingCycle BillingCycle);

/// <param name="QrCodeUri">Draw it as a QR code, or show Secret to type by hand.</param>
public sealed record TwoFactorSetupResponse(string Secret, string QrCodeUri);

/// <summary>Shown once. Only their hashes are stored.</summary>
public sealed record RecoveryCodesResponse(IReadOnlyList<string> RecoveryCodes);

public sealed record SessionResponse(Guid Id, string? DeviceInfo, string? IpAddress, DateTime CreatedAt, DateTime ExpiresAt, bool IsCurrent);

public sealed record InviteMemberRequest(
    [Required, EmailAddress, StringLength(255)] string Email,
    UserRole Role = UserRole.Viewer);

public sealed record ChangeRoleRequest(UserRole Role);

public sealed record MemberResponse(Guid Id, string FullName, string Email, UserRole Role, bool TwoFactorEnabled, DateTime CreatedAt);

public sealed record InvitationResponse(Guid Id, string Email, UserRole Role, DateTime ExpiresAt);

public sealed record MembersResponse(IReadOnlyList<MemberResponse> Members, IReadOnlyList<InvitationResponse> PendingInvitations);

/// <param name="Token">Shown once. The API sends no email yet, so whoever invites passes on the link that carries it.</param>
public sealed record InvitationCreatedResponse(InvitationResponse Invitation, string Token);
