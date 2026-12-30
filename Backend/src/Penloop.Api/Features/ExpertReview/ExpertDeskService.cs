using Microsoft.EntityFrameworkCore;
using Penloop.Api.Common;
using Penloop.Api.Features.Reports;
using Penloop.Domain.Enums;
using Penloop.Infrastructure.Email;
using Penloop.Infrastructure.Persistence;

namespace Penloop.Api.Features.ExpertReview;

/// <summary>The expert's side. It is the one place that reads across organizations, and only scans with a review request.</summary>
public sealed class ExpertDeskService(
    PenloopDbContext db, ReportsService reports, CurrentUser user, IEmailSender email, EmailMessages messages, TimeProvider clock)
{
    private const string NotYours = "Take this review first. Only the expert who took it can answer.";

    /// <summary>The oldest request comes first.</summary>
    public async Task<IReadOnlyList<ExpertReviewResponse>> ListAsync(ExpertReviewStatus? status, CancellationToken ct) =>
        await db.ExpertReviews.Where(r => status == null || r.Status == status).OrderBy(r => r.CreatedAt).Take(200).ToResponses().ToListAsync(ct);

    public async Task<ExpertDeskDetails> GetAsync(Guid id, CancellationToken ct)
    {
        var review = await db.ExpertReviews.Where(r => r.Id == id).ToResponses().SingleOrDefaultAsync(ct) ?? throw ApiException.NotFound("The review");
        return new ExpertDeskDetails(review, await db.MessagesOfAsync(id, ct), await reports.ForExpertAsync(id, ct));
    }

    public async Task<ExpertDeskDetails> TakeAsync(Guid id, CancellationToken ct)
    {
        // Two experts can click at the same moment: only one row change goes through.
        var me = user.UserId;
        var taken = await db.ExpertReviews
            .Where(r => r.Id == id && r.AssignedTo == null && r.Status != ExpertReviewStatus.Completed)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.AssignedTo, me).SetProperty(r => r.Status, ExpertReviewStatus.InReview), ct);
        var details = await GetAsync(id, ct);
        return taken == 1 ? details : throw ApiException.Conflict("Another expert already took this review.");
    }

    public async Task<ExpertDeskDetails> WriteAsync(Guid id, string body, CancellationToken ct)
    {
        if (!await MyOpen(id).AnyAsync(ct))
        {
            throw ApiException.Conflict(NotYours);
        }
        await db.AddMessageAsync(id, user.UserId, isFromExpert: true, body, clock.GetUtcNow().UtcDateTime, ct);
        return await GetAsync(id, ct);
    }

    public async Task<ExpertDeskDetails> CompleteAsync(Guid id, string finalNotes, CancellationToken ct)
    {
        var notes = finalNotes.Trim();
        var completed = await MyOpen(id).ExecuteUpdateAsync(s => s
            .SetProperty(r => r.Status, ExpertReviewStatus.Completed)
            .SetProperty(r => r.FinalNotes, notes), ct);
        if (completed == 0)
        {
            throw ApiException.Conflict(NotYours);
        }

        var client = await db.ExpertReviews.Where(r => r.Id == id && r.RequestedByUser != null)
            .Select(r => new { r.RequestedByUser!.Email, r.Scan!.Website!.Domain, r.Scan.CycleNumber }).SingleOrDefaultAsync(ct);
        if (client is not null)
        {
            email.Send(messages.ReviewReady(client.Email, client.Domain, client.CycleNumber));
        }
        return await GetAsync(id, ct);
    }

    private IQueryable<Domain.Entities.ExpertReview> MyOpen(Guid id)
    {
        var me = user.UserId;
        return db.ExpertReviews.Where(r => r.Id == id && r.AssignedTo == me && r.Status == ExpertReviewStatus.InReview);
    }
}
