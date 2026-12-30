using System.ComponentModel.DataAnnotations;
using Penloop.Domain.Enums;

namespace Penloop.Api.Features.ExpertReview;

public sealed record RequestReviewRequest(
    [Required, StringLength(4000, MinimumLength = 10, ErrorMessage = "Tell the expert what to look at, in 10 to 4000 characters.")] string Brief);

public sealed record ExpertReviewResponse(
    Guid Id, Guid ScanId, int CycleNumber, Guid WebsiteId, string Domain, string? RequestedBy, string Brief, ExpertReviewStatus Status,
    string? FinalNotes, DateTime CreatedAt);
