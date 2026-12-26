using Penloop.Api.Common;

namespace Penloop.Api.Features.Account;

/// <summary>Phase 8: profile, password, two-factor and sessions, for everyone signed in.</summary>
public static class AccountEndpoints
{
    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").WithTags("Notifications & account").RequireAuthorization();

        api.MapGet("/account", async (IAccountService account, CancellationToken ct) => (await account.GetAsync(ct)).ToOk());

        api.MapPatch("/account", async (UpdateAccountRequest request, IAccountService account, CancellationToken ct) =>
                (await account.UpdateAsync(request, ct)).ToOk())
            .Validate<UpdateAccountRequest>();

        api.MapPost("/account/password", async (ChangePasswordRequest request, IAccountService account, CancellationToken ct) =>
                (await account.ChangePasswordAsync(request, ct)).ToNoContent())
            .RequireRateLimiting("auth")
            .Validate<ChangePasswordRequest>()
            .WithSummary("Change the password. Every other session is signed out");

        api.MapPost("/account/mfa/enable", async (IAccountService account, CancellationToken ct) =>
                (await account.BeginMfaAsync(ct)).ToOk())
            .WithSummary("Start two-factor setup: returns the key and the otpauth:// link for the QR code");

        api.MapPost("/account/mfa/confirm", async (MfaCodeRequest request, IAccountService account, CancellationToken ct) =>
                (await account.ConfirmMfaAsync(request, ct)).ToOk())
            .RequireRateLimiting("auth")
            .Validate<MfaCodeRequest>()
            .WithSummary("Turn two-factor on with the first code from the app. Returns recovery codes once");

        api.MapPost("/account/mfa/recovery-codes", async (MfaCodeRequest request, IAccountService account, CancellationToken ct) =>
                (await account.NewRecoveryCodesAsync(request, ct)).ToOk())
            .RequireRateLimiting("auth")
            .Validate<MfaCodeRequest>()
            .WithSummary("10 new recovery codes for a code from the app. The old ones stop working");

        api.MapPost("/account/email/confirmation", async (IAccountService account, CancellationToken ct) =>
                (await account.SendEmailConfirmationAsync(ct)).ToNoContent())
            .RequireRateLimiting("auth")
            .WithSummary("Send the confirmation link again");

        api.MapPost("/account/mfa/disable", async (MfaCodeRequest request, IAccountService account, CancellationToken ct) =>
                (await account.DisableMfaAsync(request, ct)).ToNoContent())
            .RequireRateLimiting("auth")
            .Validate<MfaCodeRequest>();

        api.MapGet("/account/sessions", async (IAccountService account, CancellationToken ct) => Results.Ok(await account.SessionsAsync(ct)))
            .WithSummary("Devices signed in to this account");

        api.MapDelete("/account/sessions/{id:guid}", async (Guid id, IAccountService account, CancellationToken ct) =>
                (await account.RevokeSessionAsync(id, ct)).ToNoContent())
            .WithSummary("Sign a device out");

        return app;
    }
}
