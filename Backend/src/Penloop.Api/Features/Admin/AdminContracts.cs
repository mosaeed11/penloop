using FluentValidation;
using Penloop.Api.Features.ExpertReview;
using Penloop.Domain.Audit;
using Penloop.Domain.ExpertReviews;
using Penloop.Domain.Methodology;
using Penloop.Domain.Organizations;
using Penloop.Domain.Projects;
using Penloop.Domain.Scans;
using Penloop.Domain.Workers;
using Penloop.Infrastructure.Common;

namespace Penloop.Api.Features.Admin;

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
