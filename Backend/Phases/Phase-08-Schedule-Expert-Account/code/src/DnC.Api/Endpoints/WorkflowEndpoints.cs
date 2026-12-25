using DnC.Api.Common;
using DnC.Application.Common;
using DnC.Application.Workflow;

namespace DnC.Api.Endpoints;

/// <summary>Phase 8: schedules, expert review (client side), notifications and the account page.</summary>
public static class WorkflowEndpoints
{
    public static IEndpointRouteBuilder MapWorkflowEndpoints(this IEndpointRouteBuilder app)
    {
        var client = app.MapGroup("/api").WithTags("Schedules & expert review").RequireAuthorization(AuthPolicies.OrgMember);

        client.MapGet("/projects/{id:guid}/schedule", async (Guid id, IScheduleService schedules, CancellationToken ct) =>
            {
                var result = await schedules.GetForProjectAsync(id, ct);
                if (!result.Succeeded)
                {
                    return result.Error!.ToProblem();
                }
                return result.Value is null ? Results.Text("null", "application/json") : Results.Ok(result.Value);
            })
            .WithSummary("The project's schedule, or null");

        client.MapPost("/projects/{id:guid}/schedule", async (Guid id, CreateScheduleRequest request, IScheduleService schedules, CancellationToken ct) =>
                (await schedules.CreateAsync(id, request, ct)).ToCreated(s => $"/api/projects/{id}/schedule"))
            .RequireAuthorization(AuthPolicies.OrgManager)
            .Validate<CreateScheduleRequest>()
            .WithSummary("Scan daily, weekly or monthly. Every run checks domain, authorization, scope and limit again");

        client.MapPatch("/schedules/{id:guid}", async (Guid id, UpdateScheduleRequest request, IScheduleService schedules, CancellationToken ct) =>
                (await schedules.UpdateAsync(id, request, ct)).ToOk())
            .RequireAuthorization(AuthPolicies.OrgManager)
            .Validate<UpdateScheduleRequest>()
            .WithSummary("Change the frequency or next run, pause or resume");

        client.MapDelete("/schedules/{id:guid}", async (Guid id, IScheduleService schedules, CancellationToken ct) =>
                (await schedules.DeleteAsync(id, ct)).ToNoContent())
            .RequireAuthorization(AuthPolicies.OrgManager);

        client.MapPost("/projects/{id:guid}/expert-review", async (Guid id, CreateExpertReviewRequest request, IExpertReviewService reviews, CancellationToken ct) =>
                (await reviews.CreateAsync(id, request, ct)).ToCreated(r => $"/api/expert-reviews/{r.Id}"))
            .RequireAuthorization(AuthPolicies.OrgManager)
            .Validate<CreateExpertReviewRequest>()
            .WithSummary("Ask a human expert to review a completed scan (the latest one when scanId is empty)");

        client.MapGet("/projects/{id:guid}/expert-reviews", async (Guid id, IExpertReviewService reviews, CancellationToken ct) =>
            (await reviews.ListForProjectAsync(id, ct)).ToOk());

        client.MapGet("/expert-reviews/{id:guid}", async (Guid id, IExpertReviewService reviews, CancellationToken ct) =>
                (await reviews.GetAsync(id, ct)).ToOk())
            .WithSummary("Status of the review and the conversation with the expert");

        client.MapPost("/expert-reviews/{id:guid}/messages", async (Guid id, ExpertMessageRequest request, IExpertReviewService reviews, CancellationToken ct) =>
                (await reviews.SendMessageAsync(id, request, ct)).ToOk())
            .Validate<ExpertMessageRequest>();

        client.MapPost("/expert-reviews/{id:guid}/cancel", async (Guid id, IExpertReviewService reviews, CancellationToken ct) =>
                (await reviews.CancelAsync(id, ct)).ToNoContent())
            .RequireAuthorization(AuthPolicies.OrgManager)
            .WithSummary("Cancel before the expert starts");

        // Everyone signed in (clients, experts, admins) has notifications and an account.
        var me = app.MapGroup("/api").WithTags("Notifications & account").RequireAuthorization();

        me.MapGet("/notifications", async (bool? unreadOnly, int? page, int? pageSize, INotificationService notifications, CancellationToken ct) =>
                Results.Ok(await notifications.ListAsync(unreadOnly == true, new PageQuery(page, pageSize), ct)))
            .WithSummary("In-app notifications, newest first, with the unread count");

        me.MapPatch("/notifications/{id:guid}/read", async (Guid id, INotificationService notifications, CancellationToken ct) =>
            (await notifications.MarkReadAsync(id, ct)).ToNoContent());

        me.MapPost("/notifications/read-all", async (INotificationService notifications, CancellationToken ct) =>
        {
            await notifications.MarkAllReadAsync(ct);
            return Results.NoContent();
        });

        me.MapGet("/account", async (IAccountService account, CancellationToken ct) => (await account.GetAsync(ct)).ToOk());

        me.MapPatch("/account", async (UpdateAccountRequest request, IAccountService account, CancellationToken ct) =>
                (await account.UpdateAsync(request, ct)).ToOk())
            .Validate<UpdateAccountRequest>();

        me.MapPost("/account/password", async (ChangePasswordRequest request, IAccountService account, CancellationToken ct) =>
                (await account.ChangePasswordAsync(request, ct)).ToNoContent())
            .RequireRateLimiting("auth")
            .Validate<ChangePasswordRequest>()
            .WithSummary("Change the password. Every other session is signed out");

        me.MapPost("/account/mfa/enable", async (IAccountService account, CancellationToken ct) =>
                (await account.BeginMfaAsync(ct)).ToOk())
            .WithSummary("Start two-factor setup: returns the key and the otpauth:// link for the QR code");

        me.MapPost("/account/mfa/confirm", async (MfaCodeRequest request, IAccountService account, CancellationToken ct) =>
                (await account.ConfirmMfaAsync(request, ct)).ToOk())
            .RequireRateLimiting("auth")
            .Validate<MfaCodeRequest>()
            .WithSummary("Turn two-factor on with the first code from the app. Returns recovery codes once");

        me.MapPost("/account/mfa/recovery-codes", async (MfaCodeRequest request, IAccountService account, CancellationToken ct) =>
                (await account.NewRecoveryCodesAsync(request, ct)).ToOk())
            .RequireRateLimiting("auth")
            .Validate<MfaCodeRequest>()
            .WithSummary("10 new recovery codes for a code from the app. The old ones stop working");
        me.MapPost("/account/email/confirmation", async (IAccountService account, CancellationToken ct) =>
                (await account.SendEmailConfirmationAsync(ct)).ToNoContent())
            .RequireRateLimiting("auth")
            .WithSummary("Send the confirmation link again");
        me.MapPost("/account/mfa/disable", async (MfaCodeRequest request, IAccountService account, CancellationToken ct) =>
                (await account.DisableMfaAsync(request, ct)).ToNoContent())
            .RequireRateLimiting("auth")
            .Validate<MfaCodeRequest>();

        me.MapGet("/account/sessions", async (IAccountService account, CancellationToken ct) => Results.Ok(await account.SessionsAsync(ct)))
            .WithSummary("Devices signed in to this account");

        me.MapDelete("/account/sessions/{id:guid}", async (Guid id, IAccountService account, CancellationToken ct) =>
                (await account.RevokeSessionAsync(id, ct)).ToNoContent())
            .WithSummary("Sign a device out");

        return app;
    }
}
