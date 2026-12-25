using DnC.Application.Common;
using DnC.Domain.Authorizations;
using DnC.Domain.Findings;
using DnC.Domain.Scans;
using DnC.Domain.Workers;
using FluentValidation;
using Severity = DnC.Domain.Findings.Severity;

namespace DnC.Application.Workers;

// ---- What workers send and receive on /internal/* ----

public sealed record HeartbeatRequest(int? Load, double? CpuPercent, int? MemoryMb, string? Version, Guid? CurrentScanId);

public sealed record WorkerCommandMessage(Guid Id, WorkerCommandType Type, Guid? ScanId);

public sealed record HeartbeatResponse(IReadOnlyList<WorkerCommandMessage> Commands);

public sealed record JobTest(string TestId, string Name, string Category, string? OwaspMapping, string? Conditions, string? EvidenceRequirements);

/// <summary>Everything a worker needs to run a scan, and nothing more: it never sees other orgs or users.</summary>
public sealed record ScanJob(
    Guid ScanId,
    string Hostname,
    IReadOnlyList<string> InScope,
    IReadOnlyList<string> OutOfScope,
    TestProfile Profile,
    string RulesOfEngagement,
    string MethodologyVersion,
    IReadOnlyList<JobTest> Tests);

public sealed record ProgressRequest(ScanStage Stage);

public sealed record ProgressResponse(bool CancelRequested);

public sealed record ReportedEvidence(string? Request, string? Response, string? Payload, string? Notes, IReadOnlyList<string>? ScreenshotUrls);

public sealed record ReportedFinding(
    string TestId,
    string Title,
    Severity Severity,
    string Asset,
    string Endpoint,
    string? Parameter,
    string? HttpMethod,
    string? Description,
    string? Impact,
    string? Remediation,
    ReportedEvidence? Evidence);

public sealed record ReportFindingsRequest(IReadOnlyList<ReportedFinding> Findings);

public sealed record ReportFindingsResponse(int Accepted, int Duplicates);

public sealed record FailScanRequest(string Reason);

public interface IWorkerApi
{
    Task<HeartbeatResponse> HeartbeatAsync(HeartbeatRequest request, CancellationToken ct);
    Task<ScanJob?> ClaimAsync(CancellationToken ct);
    Task<Result<ProgressResponse>> ProgressAsync(Guid scanId, ProgressRequest request, CancellationToken ct);
    Task<Result<ReportFindingsResponse>> ReportFindingsAsync(Guid scanId, ReportFindingsRequest request, CancellationToken ct);
    Task<Result> CompleteAsync(Guid scanId, CancellationToken ct);
    Task<Result> FailAsync(Guid scanId, FailScanRequest request, CancellationToken ct);
    Task<Result> ConfirmCancelledAsync(Guid scanId, CancellationToken ct);
}

/// <summary>The worker calling /internal/*, set by the API key handler.</summary>
public sealed class WorkerContext
{
    public Guid? WorkerId { get; private set; }

    public Guid RequiredWorkerId => WorkerId ?? throw new InvalidOperationException("No worker for this request.");

    public void Set(Guid workerId) => WorkerId = workerId;
}

public sealed class ReportFindingsRequestValidator : AbstractValidator<ReportFindingsRequest>
{
    public const int MaxBatch = 200;

    public ReportFindingsRequestValidator()
    {
        RuleFor(x => x.Findings).NotNull().Must(f => f is null || f.Count is > 0 and <= MaxBatch)
            .WithMessage($"Send between 1 and {MaxBatch} findings per request.");
        RuleForEach(x => x.Findings).NotNull().ChildRules(f =>
        {
            f.RuleFor(x => x.TestId).NotEmpty().MaximumLength(50);
            f.RuleFor(x => x.Title).NotEmpty().MaximumLength(ScanFinding.TitleMaxLength);
            f.RuleFor(x => x.Severity).IsInEnum();
            f.RuleFor(x => x.Asset).NotEmpty().MaximumLength(253);
            f.RuleFor(x => x.Endpoint).NotEmpty().MaximumLength(2000);
            f.RuleFor(x => x.Parameter).MaximumLength(200);
        });
    }
}

public sealed class FailScanRequestValidator : AbstractValidator<FailScanRequest>
{
    public FailScanRequestValidator() => RuleFor(x => x.Reason).NotEmpty().MaximumLength(Scan.FailureReasonMaxLength);
}

public sealed class ProgressRequestValidator : AbstractValidator<ProgressRequest>
{
    public ProgressRequestValidator() => RuleFor(x => x.Stage).IsInEnum();
}
