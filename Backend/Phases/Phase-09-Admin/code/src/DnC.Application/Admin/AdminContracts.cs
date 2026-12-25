using DnC.Application.Common;
using DnC.Application.Workflow;
using DnC.Domain.Audit;
using DnC.Domain.ExpertReviews;
using DnC.Domain.Findings;
using DnC.Domain.Methodology;
using DnC.Domain.Scans;
using DnC.Domain.Workers;
using FluentValidation;
using Severity = DnC.Domain.Findings.Severity;

namespace DnC.Application.Admin;

// ---------- Overview ----------

public sealed record AdminOverview(
    int Organizations,
    int Users,
    int WorkersOnline,
    int WorkersOffline,
    int WorkersDisabled,
    int ScansQueued,
    int ScansRunning,
    int ScansFailedLast24h,
    int ScansCompletedLast24h,
    int ExpertRequestsWaiting,
    string? ReleasedMethodology);

// ---------- Workers ----------

public sealed record WorkerView(
    Guid Id,
    string Name,
    string KeyPrefix,
    WorkerState State,
    DateTimeOffset? LastHeartbeatAt,
    int? Load,
    double? CpuPercent,
    int? MemoryMb,
    string? Version,
    Guid? CurrentScanId,
    DateTimeOffset CreatedAt);

public sealed record WorkerCommandView(Guid Id, WorkerCommandType Type, Guid? ScanId, WorkerCommandStatus Status, DateTimeOffset CreatedAt, DateTimeOffset? DeliveredAt);

public sealed record WorkerDetails(WorkerView Worker, IReadOnlyList<AdminScanItem> RecentScans, IReadOnlyList<WorkerCommandView> RecentCommands);

public sealed record RegisterWorkerRequest(string Name);

/// <summary>The key is shown once, here. Only its hash is stored.</summary>
public sealed record WorkerKeyResponse(Guid WorkerId, string Name, string ApiKey);

public enum WorkerAction
{
    StopScan,
    RestartWorker,
    DisableWorker,
    EnableWorker
}

public sealed record WorkerActionRequest(WorkerAction Action, string? Reason);

// ---------- Scans across organizations ----------

public sealed record AdminScanQuery(ScanStatus? Status, Guid? OrgId, Guid? WorkerId, int? Page, int? PageSize);

public sealed record AdminScanItem(
    Guid Id,
    Guid OrgId,
    string Organization,
    Guid ProjectId,
    string Project,
    ScanStatus Status,
    ScanStage? Stage,
    ScanTrigger Trigger,
    Guid? WorkerId,
    DateTimeOffset QueuedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt,
    string? FailureReason);

// ---------- Users ----------

public sealed record AdminUserQuery(string? Search, string? Role, bool? Suspended, int? Page, int? PageSize);

public sealed record AdminUserItem(
    Guid Id,
    string FullName,
    string Email,
    string? Organization,
    IReadOnlyList<string> Roles,
    bool MfaEnabled,
    bool Suspended,
    DateTimeOffset CreatedAt);

/// <summary>Roles: the platform roles to hold (PlatformAdmin, Expert); empty = a normal client.</summary>
public sealed record UpdateUserRequest(IReadOnlyList<string>? Roles, bool? Suspended, string? Reason);

// ---------- Methodology ----------

public sealed record MethodologyVersionItem(Guid Id, string Version, MethodologyStatus Status, int Tests, DateTimeOffset CreatedAt, DateTimeOffset? ReleasedAt);

public sealed record MethodologyTestView(
    Guid Id,
    string TestId,
    string Name,
    string Category,
    string? OwaspMapping,
    string? Conditions,
    string? EvidenceRequirements,
    bool AdvancedOnly);

public sealed record MethodologyVersionDetails(
    Guid Id,
    string Version,
    string? Changelog,
    MethodologyStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ReleasedAt,
    IReadOnlyList<MethodologyTestView> Tests);

/// <summary>CopyFrom: start the draft from an earlier version's tests.</summary>
public sealed record CreateMethodologyVersionRequest(string Version, string? Changelog, Guid? CopyFrom);

public sealed record MethodologyTestRequest(
    string TestId,
    string Name,
    string Category,
    string? OwaspMapping,
    string? Conditions,
    string? EvidenceRequirements,
    bool AdvancedOnly);

// ---------- Expert requests ----------

public sealed record AdminExpertRequestItem(
    Guid Id,
    string Organization,
    string Project,
    Guid ScanId,
    ExpertRequestStatus Status,
    string? AssignedExpert,
    DateTimeOffset CreatedAt,
    DateTimeOffset? AssignedAt,
    DateTimeOffset? CompletedAt);

public sealed record AssignExpertRequest(Guid ExpertId);

// ---------- Audit log ----------

public sealed record AuditQuery(Guid? OrgId, Guid? ActorId, string? Action, Guid? TargetId, DateTimeOffset? From, DateTimeOffset? To, int? Page, int? PageSize);

public sealed record AuditLogView(
    Guid Id,
    DateTimeOffset OccurredAt,
    ActorType ActorType,
    Guid? ActorId,
    Guid? OrgId,
    string Action,
    string TargetType,
    Guid? TargetId,
    string? MetadataJson,
    string? IpAddress);

public interface IAdminService
{
    Task<AdminOverview> OverviewAsync(CancellationToken ct);

    Task<IReadOnlyList<WorkerView>> WorkersAsync(CancellationToken ct);
    Task<Result<WorkerDetails>> WorkerAsync(Guid workerId, CancellationToken ct);
    Task<Result<WorkerKeyResponse>> RegisterWorkerAsync(RegisterWorkerRequest request, CancellationToken ct);
    Task<Result<WorkerKeyResponse>> RotateWorkerKeyAsync(Guid workerId, CancellationToken ct);
    Task<Result<WorkerView>> WorkerActionAsync(Guid workerId, WorkerActionRequest request, CancellationToken ct);

    Task<PagedResult<AdminScanItem>> ScansAsync(AdminScanQuery query, CancellationToken ct);

    Task<PagedResult<AdminUserItem>> UsersAsync(AdminUserQuery query, CancellationToken ct);
    Task<Result<AdminUserItem>> UpdateUserAsync(Guid userId, UpdateUserRequest request, CancellationToken ct);

    Task<PagedResult<AdminExpertRequestItem>> ExpertRequestsAsync(ExpertRequestStatus? status, PageQuery page, CancellationToken ct);
    Task<Result<ExpertReviewResponse>> ExpertRequestAsync(Guid requestId, CancellationToken ct);
    Task<Result<ExpertReviewResponse>> AssignExpertAsync(Guid requestId, AssignExpertRequest request, CancellationToken ct);

    Task<PagedResult<AuditLogView>> AuditLogAsync(AuditQuery query, CancellationToken ct);
}

public interface IMethodologyAdminService
{
    Task<IReadOnlyList<MethodologyVersionItem>> VersionsAsync(CancellationToken ct);
    Task<Result<MethodologyVersionDetails>> VersionAsync(Guid versionId, CancellationToken ct);
    Task<Result<MethodologyVersionDetails>> CreateVersionAsync(CreateMethodologyVersionRequest request, CancellationToken ct);
    Task<Result<MethodologyVersionDetails>> ReleaseAsync(Guid versionId, CancellationToken ct);
    Task<Result<MethodologyTestView>> AddTestAsync(Guid versionId, MethodologyTestRequest request, CancellationToken ct);
    Task<Result<MethodologyTestView>> UpdateTestAsync(Guid testId, MethodologyTestRequest request, CancellationToken ct);
    Task<Result> DeleteTestAsync(Guid testId, CancellationToken ct);
    Task<Result> DeleteDraftAsync(Guid versionId, CancellationToken ct);
}

// ---------- Expert panel ----------

public sealed record ExpertRequestItem(
    Guid Id,
    string Organization,
    string Project,
    string Hostname,
    ExpertRequestStatus Status,
    DateTimeOffset AssignedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt);

public sealed record ExpertFindingView(
    Guid Id,
    Guid FindingId,
    string TestId,
    string Title,
    Severity Severity,
    FindingStatus? Status,
    string Asset,
    string Endpoint,
    string? Parameter,
    string? Description,
    string? Impact,
    string? Remediation,
    string? EvidenceRequest,
    string? EvidenceResponse,
    FindingSource Source,
    ValidationStatus Validation,
    string? ValidationNote,
    bool MarkedFalsePositiveByClient,
    string? ClientFalsePositiveReason,
    bool NotRetested);

/// <summary>Everything the expert works from: the frozen package, the findings as they are now, and the thread.</summary>
public sealed record ExpertWorkspace(
    ExpertReviewResponse Request,
    string AssessmentPackageJson,
    IReadOnlyList<ExpertFindingView> Findings);

/// <summary>FindingId is the scan finding row (ExpertFindingView.Id) on this request's scan.</summary>
public sealed record ValidateFindingRequest(Guid FindingId, ValidationStatus Decision, string? Note);

/// <summary>FindingId as in ValidateFindingRequest. Note: how the expert checked that it is gone.</summary>
public sealed record MarkFindingFixedRequest(Guid FindingId, string Note);

public sealed record ManualFindingRequest(
    string TestId,
    string Title,
    Severity Severity,
    string Endpoint,
    string? Parameter,
    string? HttpMethod,
    string? Description,
    string? Impact,
    string? Remediation,
    string? EvidenceRequest,
    string? EvidenceResponse);

public sealed record CompleteReviewRequest(string Summary);

public interface IExpertPanelService
{
    Task<IReadOnlyList<ExpertRequestItem>> RequestsAsync(ExpertRequestStatus? status, CancellationToken ct);
    Task<Result<ExpertWorkspace>> OpenAsync(Guid requestId, CancellationToken ct);
    Task<Result<ExpertFindingView>> ValidateAsync(Guid requestId, ValidateFindingRequest request, CancellationToken ct);
    Task<Result> MarkFixedAsync(Guid requestId, MarkFindingFixedRequest request, CancellationToken ct);
    Task<Result<ExpertFindingView>> AddFindingAsync(Guid requestId, ManualFindingRequest request, CancellationToken ct);
    Task<Result<ExpertMessageView>> SendMessageAsync(Guid requestId, ExpertMessageRequest request, CancellationToken ct);
    Task<Result<ExpertReviewResponse>> CompleteAsync(Guid requestId, CompleteReviewRequest request, CancellationToken ct);
}

// ---------- Validators ----------

public sealed class RegisterWorkerRequestValidator : AbstractValidator<RegisterWorkerRequest>
{
    public RegisterWorkerRequestValidator() => RuleFor(r => r.Name).NotEmpty().MaximumLength(Worker.NameMaxLength);
}

public sealed class WorkerActionRequestValidator : AbstractValidator<WorkerActionRequest>
{
    public WorkerActionRequestValidator()
    {
        RuleFor(r => r.Action).IsInEnum();
        RuleFor(r => r.Reason).MaximumLength(500);
    }
}

public sealed class UpdateUserRequestValidator : AbstractValidator<UpdateUserRequest>
{
    private static readonly string[] Allowed = [PlatformRoles.PlatformAdmin, PlatformRoles.Expert];

    public UpdateUserRequestValidator()
    {
        RuleFor(r => r).Must(r => r.Roles is not null || r.Suspended is not null).WithMessage("Send roles, suspended or both.");
        RuleForEach(r => r.Roles).Must(role => Allowed.Contains(role)).WithMessage("Unknown role. Use PlatformAdmin or Expert.");
        RuleFor(r => r.Reason).MaximumLength(500);
    }
}

public sealed class CreateMethodologyVersionRequestValidator : AbstractValidator<CreateMethodologyVersionRequest>
{
    public CreateMethodologyVersionRequestValidator()
    {
        RuleFor(r => r.Version).NotEmpty().MaximumLength(20).Matches(@"^[0-9A-Za-z.\-]+$").WithMessage("Use something like 1.0 or 1.5-beta.");
        RuleFor(r => r.Changelog).MaximumLength(MethodologyTest.TextMaxLength);
    }
}

public sealed class MethodologyTestRequestValidator : AbstractValidator<MethodologyTestRequest>
{
    public MethodologyTestRequestValidator()
    {
        RuleFor(r => r.TestId).NotEmpty().MaximumLength(30).Matches(@"^[A-Za-z0-9\-]+$").WithMessage("Use a code such as DNC-INJ-001.");
        RuleFor(r => r.Name).NotEmpty().MaximumLength(200);
        RuleFor(r => r.Category).NotEmpty().MaximumLength(100);
        RuleFor(r => r.OwaspMapping).MaximumLength(100);
        RuleFor(r => r.Conditions).MaximumLength(MethodologyTest.TextMaxLength);
        RuleFor(r => r.EvidenceRequirements).MaximumLength(MethodologyTest.TextMaxLength);
    }
}

public sealed class AssignExpertRequestValidator : AbstractValidator<AssignExpertRequest>
{
    public AssignExpertRequestValidator() => RuleFor(r => r.ExpertId).NotEmpty();
}

public sealed class ValidateFindingRequestValidator : AbstractValidator<ValidateFindingRequest>
{
    public ValidateFindingRequestValidator()
    {
        RuleFor(r => r.FindingId).NotEmpty();
        RuleFor(r => r.Decision).IsInEnum().NotEqual(ValidationStatus.Pending).WithMessage("Choose confirmed or false_positive.");
        RuleFor(r => r.Note).MaximumLength(Finding.FalsePositiveReasonMaxLength);
        RuleFor(r => r.Note).NotEmpty().When(r => r.Decision == ValidationStatus.FalsePositive)
            .WithMessage("Say why it is a false positive; the client sees this.");
    }
}

public sealed class MarkFindingFixedRequestValidator : AbstractValidator<MarkFindingFixedRequest>
{
    public MarkFindingFixedRequestValidator()
    {
        RuleFor(r => r.FindingId).NotEmpty();
        RuleFor(r => r.Note).NotEmpty().MaximumLength(Finding.FalsePositiveReasonMaxLength)
            .WithMessage("Say how you checked that it is fixed.");
    }
}

public sealed class ManualFindingRequestValidator : AbstractValidator<ManualFindingRequest>
{
    public ManualFindingRequestValidator()
    {
        RuleFor(r => r.TestId).NotEmpty().MaximumLength(30);
        RuleFor(r => r.Title).NotEmpty().MaximumLength(ScanFinding.TitleMaxLength);
        RuleFor(r => r.Severity).IsInEnum();
        RuleFor(r => r.Endpoint).NotEmpty().MaximumLength(2000);
        RuleFor(r => r.Parameter).MaximumLength(200);
        RuleFor(r => r.HttpMethod).MaximumLength(10);
        RuleFor(r => r.Description).NotEmpty().MaximumLength(ScanFinding.TextMaxLength);
        RuleFor(r => r.Impact).MaximumLength(ScanFinding.TextMaxLength);
        RuleFor(r => r.Remediation).NotEmpty().MaximumLength(ScanFinding.TextMaxLength);
        RuleFor(r => r.EvidenceRequest).MaximumLength(ScanFinding.TextMaxLength);
        RuleFor(r => r.EvidenceResponse).MaximumLength(ScanFinding.TextMaxLength);
    }
}

public sealed class CompleteReviewRequestValidator : AbstractValidator<CompleteReviewRequest>
{
    public CompleteReviewRequestValidator() => RuleFor(r => r.Summary).NotEmpty().MinimumLength(20).MaximumLength(8000);
}
