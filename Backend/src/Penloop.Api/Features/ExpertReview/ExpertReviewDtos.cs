using System.ComponentModel.DataAnnotations;
using Penloop.Domain.Enums;
using Penloop.Infrastructure.Services;

namespace Penloop.Api.Features.ExpertReview;

public sealed record RequestReviewRequest(
    [Required, StringLength(4000, MinimumLength = 10, ErrorMessage = "Tell the expert what to look at, in 10 to 4000 characters.")] string Brief);

public sealed record ReviewMessageRequest([Required, StringLength(4000)] string Body);

public sealed record CompleteReviewRequest(
    [Required, StringLength(20000, MinimumLength = 10, ErrorMessage = "Write the result in 10 to 20000 characters.")] string FinalNotes);

public sealed record ExpertReviewResponse(
    Guid Id, Guid ScanId, int CycleNumber, Guid WebsiteId, string Domain, string? RequestedBy, string? AssignedTo, string Brief,
    ExpertReviewStatus Status, string? FinalNotes, DateTime CreatedAt);

/// <param name="Author">Null when that account was removed.</param>
public sealed record ReviewMessageResponse(Guid Id, string? Author, bool IsFromExpert, string Body, DateTime CreatedAt);

public sealed record ExpertReviewDetails(ExpertReviewResponse Review, IReadOnlyList<ReviewMessageResponse> Messages);

/// <summary>What an expert works with: the request, the conversation and the report of that one scan.</summary>
public sealed record ExpertDeskDetails(ExpertReviewResponse Review, IReadOnlyList<ReviewMessageResponse> Messages, ScanReport Report);
