using FluentValidation;
using Penloop.Api.Common;

namespace Penloop.Api.Features.Auth;

// Shape checks only (required, length, format).
// Password strength rules come from Identity's PasswordOptions, so they live in one place.

public sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Email).NotEmpty().DeliverableEmail().MaximumLength(256);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(128);
        RuleFor(x => x.OrganizationName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.LegalVersion).NotEmpty().MaximumLength(20);
    }
}

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().MaximumLength(256);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(128);
    }
}

public sealed class LoginMfaRequestValidator : AbstractValidator<LoginMfaRequest>
{
    public LoginMfaRequestValidator()
    {
        RuleFor(x => x.MfaToken).NotEmpty();

        RuleFor(x => x)
            .Must(x => string.IsNullOrWhiteSpace(x.Code) != string.IsNullOrWhiteSpace(x.RecoveryCode))
            .WithName("Code")
            .WithMessage("Send either the authenticator code or a recovery code.");

        RuleFor(x => x.Code).Matches(@"^\d{6}$").When(x => !string.IsNullOrWhiteSpace(x.Code));
        RuleFor(x => x.RecoveryCode).MaximumLength(20);
    }
}

public sealed class ForgotPasswordRequestValidator : AbstractValidator<ForgotPasswordRequest>
{
    public ForgotPasswordRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
    }
}

public sealed class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Token).NotEmpty().MaximumLength(1024);
        RuleFor(x => x.NewPassword).NotEmpty().MaximumLength(128);
    }
}
