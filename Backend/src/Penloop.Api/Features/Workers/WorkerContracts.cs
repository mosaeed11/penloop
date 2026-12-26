using FluentValidation;
using Penloop.Domain.Authorizations;
using Penloop.Domain.Findings;
using Penloop.Domain.Methodology;
using Penloop.Domain.Projects;
using Penloop.Domain.Scans;
using Penloop.Domain.Workers;
using Penloop.Infrastructure.Common;
using Severity = Penloop.Domain.Findings.Severity;

namespace Penloop.Api.Features.Workers;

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

/// <summary>One place where a test ran and got a real answer from the target, whether or not it found anything.</summary>
public sealed record TestedPlace(string TestId, string Asset, string Endpoint, string? Parameter);

/// <summary>A missing finding is fixed only if its place is listed here. Anything else was not retested and stays open.</summary>
public sealed record CompleteScanRequest(IReadOnlyList<TestedPlace> Tested);

public interface IWorkerApi
{
    Task<HeartbeatResponse> HeartbeatAsync(HeartbeatRequest request, CancellationToken ct);
    Task<ScanJob?> ClaimAsync(CancellationToken ct);
    Task<Result<ProgressResponse>> ProgressAsync(Guid scanId, ProgressRequest request, CancellationToken ct);
    Task<Result<ReportFindingsResponse>> ReportFindingsAsync(Guid scanId, ReportFindingsRequest request, CancellationToken ct);
    Task<Result> CompleteAsync(Guid scanId, CompleteScanRequest request, CancellationToken ct);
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

public sealed class CompleteScanRequestValidator : AbstractValidator<CompleteScanRequest>
{
    public const int MaxTested = 10_000;

    public CompleteScanRequestValidator()
    {
        RuleFor(x => x.Tested).NotNull().Must(t => t is null || t.Count <= MaxTested)
            .WithMessage($"Send at most {MaxTested} tested places; an empty list means nothing was retested.");
        RuleForEach(x => x.Tested).NotNull().ChildRules(t =>
        {
            t.RuleFor(x => x.TestId).NotEmpty().MaximumLength(50);
            t.RuleFor(x => x.Asset).NotEmpty().MaximumLength(253);
            t.RuleFor(x => x.Endpoint).NotEmpty().MaximumLength(2000);
            t.RuleFor(x => x.Parameter).MaximumLength(200);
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
