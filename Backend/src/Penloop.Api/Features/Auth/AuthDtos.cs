using System.ComponentModel.DataAnnotations;
using Penloop.Domain.Enums;

namespace Penloop.Api.Features.Auth;

public sealed record RegisterRequest(
    [Required, StringLength(150)] string FullName,
    [Required, EmailAddress, StringLength(255)] string Email,
    [Required, StringLength(150)] string OrganizationName,
    [Required, StringLength(128, MinimumLength = 12, ErrorMessage = "Use a password of at least 12 characters.")] string Password);

/// <param name="TwoFactorCode">Only when 2FA is on: the 6 digits of the app, or one recovery code.</param>
public sealed record LoginRequest(
    [Required, StringLength(255)] string Email,
    [Required, StringLength(128)] string Password,
    [StringLength(40)] string? TwoFactorCode = null);

/// <param name="RefreshToken">Mobile sends it here. The website leaves it out, the browser sends the cookie.</param>
public sealed record RefreshRequest([StringLength(200)] string? RefreshToken = null);

public sealed record AcceptInvitationRequest(
    [Required, StringLength(200)] string Token,
    [Required, StringLength(150)] string FullName,
    [Required, StringLength(128, MinimumLength = 12, ErrorMessage = "Use a password of at least 12 characters.")] string Password);

public sealed record ForgotPasswordRequest([Required, EmailAddress, StringLength(255)] string Email);

public sealed record ResetPasswordRequest(
    [Required, StringLength(200)] string Token,
    [Required, StringLength(128, MinimumLength = 12, ErrorMessage = "Use a password of at least 12 characters.")] string Password);

/// <summary>
/// When TwoFactorRequired is true there are no tokens yet: send the same login again with TwoFactorCode.
/// RefreshToken is filled only for the mobile app (header "X-Client: mobile"); a browser gets it as an HttpOnly cookie.
/// </summary>
public sealed record AuthResponse(
    bool TwoFactorRequired, string? AccessToken = null, DateTime? AccessTokenExpiresAt = null, string? RefreshToken = null, AuthUser? User = null);

public sealed record AuthUser(Guid Id, string FullName, string Email, UserRole Role, Guid OrganizationId, string OrganizationName, bool IsExpert);
