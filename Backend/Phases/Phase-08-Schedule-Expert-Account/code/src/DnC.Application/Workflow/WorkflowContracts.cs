using DnC.Application.Common;
using DnC.Domain.ExpertReviews;
using DnC.Domain.Notifications;
using DnC.Domain.Schedules;
using FluentValidation;

namespace DnC.Application.Workflow;

// ---------- Schedules ----------

public sealed record CreateScheduleRequest(ScheduleFrequency Frequency, DateTimeOffset? FirstRunAt);

public sealed record UpdateScheduleRequest(ScheduleFrequency? Frequency, DateTimeOffset? NextRunAt, bool? IsActive);

public sealed record ScheduleResponse(
    Guid Id,
    Guid ProjectId,
    ScheduleFrequency Frequency,
    bool IsActive,
    DateTimeOffset NextRunAt,
    DateTimeOffset? LastRunAt,
    ScheduleRunOutcome? LastRunOutcome,
    string? LastRunMessage,
    Guid? LastScanId);

public interface IScheduleService
{
    Task<Result<ScheduleResponse?>> GetForProjectAsync(Guid projectId, CancellationToken ct);
    Task<Result<ScheduleResponse>> CreateAsync(Guid projectId, CreateScheduleRequest request, CancellationToken ct);
    Task<Result<ScheduleResponse>> UpdateAsync(Guid scheduleId, UpdateScheduleRequest request, CancellationToken ct);
    Task<Result> DeleteAsync(Guid scheduleId, CancellationToken ct);
}

// ---------- Expert review (client side) ----------

public sealed record CreateExpertReviewRequest(Guid? ScanId, string? Notes);

public sealed record ExpertMessageRequest(string Body);

public sealed record ExpertMessageView(Guid Id, MessageSenderRole SenderRole, string SenderName, string Body, DateTimeOffset CreatedAt);

public sealed record ExpertReviewResponse(
    Guid Id,
    Guid ProjectId,
    Guid ScanId,
    ExpertRequestStatus Status,
    string? Notes,
    string? AssignedExpertName,
    DateTimeOffset CreatedAt,
    DateTimeOffset? AssignedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    string? FinalSummary,
    Guid? FinalReportId,
    IReadOnlyList<ExpertMessageView> Messages);

public sealed record ExpertReviewListItem(Guid Id, Guid ScanId, ExpertRequestStatus Status, DateTimeOffset CreatedAt, DateTimeOffset? CompletedAt);

public interface IExpertReviewService
{
    Task<Result<ExpertReviewResponse>> CreateAsync(Guid projectId, CreateExpertReviewRequest request, CancellationToken ct);
    Task<Result<IReadOnlyList<ExpertReviewListItem>>> ListForProjectAsync(Guid projectId, CancellationToken ct);
    Task<Result<ExpertReviewResponse>> GetAsync(Guid requestId, CancellationToken ct);
    Task<Result<ExpertMessageView>> SendMessageAsync(Guid requestId, ExpertMessageRequest request, CancellationToken ct);
    Task<Result> CancelAsync(Guid requestId, CancellationToken ct);
}

// ---------- Notifications ----------

public sealed record NotificationView(Guid Id, NotificationType Type, string Title, string? PayloadJson, DateTimeOffset CreatedAt, DateTimeOffset? ReadAt);

public sealed record NotificationList(int Unread, PagedResult<NotificationView> Page);

public interface INotificationService
{
    Task<NotificationList> ListAsync(bool unreadOnly, PageQuery page, CancellationToken ct);
    Task<Result> MarkReadAsync(Guid notificationId, CancellationToken ct);
    Task MarkAllReadAsync(CancellationToken ct);
}

// ---------- Account ----------

public sealed record AccountResponse(Guid Id, string FullName, string Email, bool EmailConfirmed, bool MfaEnabled, string? OrganizationName, string? OrganizationRole, IReadOnlyList<string> PlatformRoles);

public sealed record UpdateAccountRequest(string FullName);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

/// <summary>The secret to add to an authenticator app. The QR code is drawn by the frontend from AuthenticatorUri.</summary>
public sealed record MfaSetupResponse(string SharedKey, string AuthenticatorUri);

public sealed record MfaCodeRequest(string Code);

public sealed record MfaEnabledResponse(IReadOnlyList<string> RecoveryCodes);

/// <summary>From the link in the confirmation email: /verify-email?uid=..&token=..</summary>
public sealed record VerifyEmailRequest(Guid UserId, string Token);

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

/// <summary>Anonymous: the person may open the link on a device where they are not signed in.</summary>
public interface IEmailVerificationService
{
    Task<Result> VerifyAsync(VerifyEmailRequest request, CancellationToken ct);
}

// ---------- Validators ----------

public sealed class VerifyEmailRequestValidator : AbstractValidator<VerifyEmailRequest>
{
    public VerifyEmailRequestValidator()
    {
        RuleFor(r => r.UserId).NotEmpty();
        RuleFor(r => r.Token).NotEmpty().MaximumLength(1000);
    }
}

public sealed class CreateScheduleRequestValidator : AbstractValidator<CreateScheduleRequest>
{
    public CreateScheduleRequestValidator() => RuleFor(x => x.Frequency).IsInEnum();
}

public sealed class UpdateScheduleRequestValidator : AbstractValidator<UpdateScheduleRequest>
{
    public UpdateScheduleRequestValidator()
    {
        RuleFor(x => x.Frequency).IsInEnum().When(x => x.Frequency is not null);
        RuleFor(x => x).Must(x => x.Frequency is not null || x.NextRunAt is not null || x.IsActive is not null)
            .WithMessage("Nothing to change.");
    }
}

public sealed class CreateExpertReviewRequestValidator : AbstractValidator<CreateExpertReviewRequest>
{
    public CreateExpertReviewRequestValidator() => RuleFor(x => x.Notes).MaximumLength(ExpertRequest.NotesMaxLength);
}

public sealed class ExpertMessageRequestValidator : AbstractValidator<ExpertMessageRequest>
{
    public ExpertMessageRequestValidator() => RuleFor(x => x.Body).NotEmpty().MaximumLength(ExpertRequestMessage.BodyMaxLength);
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
