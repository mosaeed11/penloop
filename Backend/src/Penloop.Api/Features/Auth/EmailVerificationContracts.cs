using FluentValidation;
using Penloop.Infrastructure.Common;

namespace Penloop.Api.Features.Auth;

/// <summary>From the link in the confirmation email: /verify-email?uid=..&token=..</summary>
public sealed record VerifyEmailRequest(Guid UserId, string Token);

/// <summary>Anonymous: the person may open the link on a device where they are not signed in.</summary>
public interface IEmailVerificationService
{
    Task<Result> VerifyAsync(VerifyEmailRequest request, CancellationToken ct);
}

public sealed class VerifyEmailRequestValidator : AbstractValidator<VerifyEmailRequest>
{
    public VerifyEmailRequestValidator()
    {
        RuleFor(r => r.UserId).NotEmpty();
        RuleFor(r => r.Token).NotEmpty().MaximumLength(1000);
    }
}
