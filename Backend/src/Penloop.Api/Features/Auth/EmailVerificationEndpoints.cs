using Penloop.Api.Common;

namespace Penloop.Api.Features.Auth;

/// <summary>Confirming an email address from the link in the email.</summary>
public static class EmailVerificationEndpoints
{
    public static IEndpointRouteBuilder MapEmailVerificationEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/v1/auth/verify-email", async (VerifyEmailRequest request, IEmailVerificationService svc, CancellationToken ct) =>
                (await svc.VerifyAsync(request, ct)).ToNoContent())
            .WithTags("Auth")
            .AllowAnonymous()
            .RequireRateLimiting(AuthEndpoints.RateLimitPolicy)
            .Validate<VerifyEmailRequest>()
            .WithSummary("From the link in the confirmation email");

        return app;
    }
}
