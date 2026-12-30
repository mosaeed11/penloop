using Microsoft.EntityFrameworkCore;
using Penloop.Domain.Entities;
using Penloop.Infrastructure.Persistence;

namespace Penloop.Api.Features.ExpertReview;

/// <summary>Shared by the client's side and the expert's side. Who may see the review is checked before these.</summary>
internal static class ReviewQueries
{
    public static IQueryable<ExpertReviewResponse> ToResponses(this IQueryable<Domain.Entities.ExpertReview> reviews) => reviews
        .Select(r => new ExpertReviewResponse(
            r.Id, r.ScanId, r.Scan!.CycleNumber, r.Scan.WebsiteId, r.Scan.Website!.Domain, r.RequestedByUser!.FullName, r.AssignedToUser!.FullName,
            r.Brief, r.Status, r.FinalNotes, r.CreatedAt));

    public static async Task<IReadOnlyList<ReviewMessageResponse>> MessagesOfAsync(this PenloopDbContext db, Guid reviewId, CancellationToken ct) =>
        await db.ExpertReviewMessages.Where(m => m.ReviewId == reviewId)
            .OrderBy(m => m.CreatedAt).ThenBy(m => m.Id)
            .Select(m => new ReviewMessageResponse(m.Id, m.Author!.FullName, m.IsFromExpert, m.Body, m.CreatedAt))
            .ToListAsync(ct);

    public static Task AddMessageAsync(
        this PenloopDbContext db, Guid reviewId, Guid authorId, bool isFromExpert, string body, DateTime now, CancellationToken ct)
    {
        db.ExpertReviewMessages.Add(new ExpertReviewMessage
        {
            ReviewId = reviewId, AuthorId = authorId, IsFromExpert = isFromExpert, Body = body.Trim(), CreatedAt = now
        });
        return db.SaveChangesAsync(ct);
    }
}
