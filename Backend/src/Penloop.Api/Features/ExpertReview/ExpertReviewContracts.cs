using FluentValidation;
using Penloop.Domain.ExpertReviews;
using Penloop.Infrastructure.Common;

namespace Penloop.Api.Features.ExpertReview;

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

public sealed class CreateExpertReviewRequestValidator : AbstractValidator<CreateExpertReviewRequest>
{
    public CreateExpertReviewRequestValidator() => RuleFor(x => x.Notes).MaximumLength(ExpertRequest.NotesMaxLength);
}

public sealed class ExpertMessageRequestValidator : AbstractValidator<ExpertMessageRequest>
{
    public ExpertMessageRequestValidator() => RuleFor(x => x.Body).NotEmpty().MaximumLength(ExpertRequestMessage.BodyMaxLength);
}
