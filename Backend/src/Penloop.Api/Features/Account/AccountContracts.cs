using FluentValidation;
using Penloop.Infrastructure.Common;

namespace Penloop.Api.Features.Account;

public sealed record AccountResponse(Guid Id, string FullName, string Email, bool EmailConfirmed, bool MfaEnabled, string? OrganizationName, string? OrganizationRole, IReadOnlyList<string> PlatformRoles);

public sealed record UpdateAccountRequest(string FullName);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

/// <summary>The secret to add to an authenticator app. The QR code is drawn by the frontend from AuthenticatorUri.</summary>
public sealed record MfaSetupResponse(string SharedKey, string AuthenticatorUri);

public sealed record MfaCodeRequest(string Code);

public sealed record MfaEnabledResponse(IReadOnlyList<string> RecoveryCodes);

public sealed record SessionView(Guid Id, string? UserAgent, string? IpAddress, DateTimeOffset CreatedAt, DateTimeOffset LastUsedAt, bool IsCurrent);

public interface IAccountService
{
    Task<Result<AccountResponse>> GetAsync(CancellationToken ct);
    Task<Result<AccountResponse>> UpdateAsync(UpdateAccountRequest request, CancellationToken ct);
    Task<Result> ChangePasswordAsync(ChangePasswordRequest request, CancellationToken ct);
    Task<Result<MfaSetupResponse>> BeginMfaAsync(CancellationToken ct);
    Task<Result<MfaEnabledResponse>> ConfirmMfaAsync(MfaCodeRequest request, CancellationToken ct);
    Task<Result> DisableMfaAsync(MfaCodeRequest request, CancellationToken ct);
    Task<IReadOnlyList<SessionView>> SessionsAsync(CancellationToken ct);
    Task<Result> RevokeSessionAsync(Guid sessionId, CancellationToken ct);
    Task<Result<MfaEnabledResponse>> NewRecoveryCodesAsync(MfaCodeRequest request, CancellationToken ct);
    Task<Result> SendEmailConfirmationAsync(CancellationToken ct);
}

public sealed class UpdateAccountRequestValidator : AbstractValidator<UpdateAccountRequest>
{
    public UpdateAccountRequestValidator() => RuleFor(x => x.FullName).NotEmpty().MaximumLength(100);
}

public sealed class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty();
        RuleFor(x => x.NewPassword).NotEmpty().MinimumLength(8).MaximumLength(128);
    }
}

public sealed class MfaCodeRequestValidator : AbstractValidator<MfaCodeRequest>
{
    public MfaCodeRequestValidator() => RuleFor(x => x.Code).NotEmpty().MaximumLength(20);
}
