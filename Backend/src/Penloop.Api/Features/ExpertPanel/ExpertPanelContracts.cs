using FluentValidation;
using Penloop.Api.Features.ExpertReview;
using Penloop.Domain.ExpertReviews;
using Penloop.Domain.Findings;
using Penloop.Domain.Organizations;
using Penloop.Domain.Projects;
using Penloop.Infrastructure.Common;
using Severity = Penloop.Domain.Findings.Severity;

namespace Penloop.Api.Features.ExpertPanel;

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
