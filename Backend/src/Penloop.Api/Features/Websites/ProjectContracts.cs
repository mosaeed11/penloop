using FluentValidation;
using Penloop.Domain.Authorizations;
using Penloop.Domain.Projects;
using Penloop.Domain.Scans;
using Penloop.Infrastructure.Common;

namespace Penloop.Api.Features.Websites;

public sealed record CreateProjectRequest(string Name, string Domain, string? Notes);

/// <summary>
/// PATCH: send only what changes. Notes "" clears them. The domain is not here on purpose:
/// changing it needs a new verification, so it has its own endpoint (PUT /domain).
/// </summary>
public sealed record UpdateProjectRequest(string? Name, string? Notes);

public sealed record ProjectListQuery(int? Page, int? PageSize, string? Search);

/// <summary>What the frontend should send the user to next.</summary>
public static class NextStep
{
    public const string VerifyDomain = "verify";
    public const string Authorize = "authorize";
    public const string StartScan = "scan";
    public const string WaitForScan = "wait_for_scan";
}

public sealed record ScanBrief(
    Guid Id,
    ScanStatus Status,
    ScanStage? Stage,
    DateTimeOffset QueuedAt,
    DateTimeOffset? FinishedAt,
    ScanSummary Summary);

public sealed record ProjectListItem(
    Guid Id,
    string Name,
    string Domain,
    DomainStatus DomainStatus,
    ScanBrief? LastScan,
    DateTimeOffset CreatedAt);

public sealed record DomainInfo(
    string Hostname,
    DomainStatus Status,
    DateTimeOffset? VerifiedAt,
    DateTimeOffset? LastCheckedAt,
    DomainCheckOutcome? LastCheckOutcome);

public sealed record AuthorizationBrief(
    Guid Id,
    TestProfile Profile,
    IReadOnlyList<string> InScope,
    IReadOnlyList<string> OutOfScope,
    DateTimeOffset AcceptedAt,
    DateTimeOffset ExpiresAt);

public sealed record TimelineEntry(DateTimeOffset At, string Event, string? Detail);

public sealed record ProjectDetails(
    Guid Id,
    string Name,
    string? Notes,
    DomainInfo Domain,
    AuthorizationBrief? Authorization,
    ScanBrief? LastScan,
    string NextStep,
    bool NeedsReassessment,
    IReadOnlyList<TimelineEntry> Timeline,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record DashboardProject(
    Guid Id,
    string Name,
    string Domain,
    DomainStatus DomainStatus,
    ScanBrief? LastScan,
    ScanBrief? LastCompletedScan);

/// <summary>Open findings are the counts of each project's last completed scan, added up.</summary>
public sealed record DashboardResponse(
    int Projects,
    int ActiveScans,
    int Critical,
    int High,
    int Medium,
    int Low,
    int Info,
    int Regressions,
    IReadOnlyList<DashboardProject> Items);

public interface IProjectService
{
    Task<PagedResult<ProjectListItem>> ListAsync(ProjectListQuery query, CancellationToken ct);
    Task<Result<ProjectDetails>> CreateAsync(CreateProjectRequest request, CancellationToken ct);
    Task<Result<ProjectDetails>> GetAsync(Guid projectId, CancellationToken ct);
    Task<Result<ProjectDetails>> UpdateAsync(Guid projectId, UpdateProjectRequest request, CancellationToken ct);
    Task<DashboardResponse> GetDashboardAsync(CancellationToken ct);
}

public sealed class CreateProjectRequestValidator : AbstractValidator<CreateProjectRequest>
{
    public CreateProjectRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(Project.NameMaxLength);
        RuleFor(x => x.Notes).MaximumLength(Project.NotesMaxLength);
        RuleFor(x => x.Domain)
            .NotEmpty()
            .Must(d => Hostname.TryNormalize(d, out _))
            .WithMessage("Enter a domain such as shop.example.com (no IP addresses).");
    }
}

public sealed class UpdateProjectRequestValidator : AbstractValidator<UpdateProjectRequest>
{
    public UpdateProjectRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(Project.NameMaxLength).When(x => x.Name is not null);
        RuleFor(x => x.Notes).MaximumLength(Project.NotesMaxLength);
        RuleFor(x => x).Must(x => x.Name is not null || x.Notes is not null)
            .WithName("body").WithMessage("Send name or notes.");
    }
}
