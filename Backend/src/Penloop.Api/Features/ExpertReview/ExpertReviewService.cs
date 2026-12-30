using Microsoft.EntityFrameworkCore;
using Penloop.Api.Common;
using Penloop.Domain.Enums;
using Penloop.Domain.Rules;
using Penloop.Infrastructure.Persistence;

namespace Penloop.Api.Features.ExpertReview;

public sealed class ExpertReviewService(PenloopDbContext db, CurrentUser user, TimeProvider clock)
{
    public async Task<ExpertReviewResponse> RequestAsync(Guid scanId, string brief, CancellationToken ct)
    {
        // The lock keeps a double click from sending the same request twice.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var scan = await db.SecurityScans
            .FromSql($"SELECT s.* FROM security_scans s JOIN websites w ON w.id = s.website_id WHERE s.id = {scanId} AND w.organization_id = {user.OrganizationId} FOR UPDATE")
            .AsNoTracking().SingleOrDefaultAsync(ct) ?? throw ApiException.NotFound("The scan");
        if (scan.Status != ScanStatus.Completed)
        {
            throw ApiException.Conflict("An expert can review a scan after it is completed.");
        }
        var tier = await db.Organizations.Where(o => o.Id == user.OrganizationId).Select(o => o.PlanTier).SingleAsync(ct);
        if (!PlanCatalog.Get(tier).ExpertReviews)
        {
            throw ApiException.Forbidden("Expert reviews are part of the Expert / Hybrid plan.");
        }
        if (await db.ExpertReviews.AnyAsync(r => r.ScanId == scanId && r.Status != ExpertReviewStatus.Completed, ct))
        {
            throw ApiException.Conflict("This scan already has an open review request.");
        }

        var review = new Domain.Entities.ExpertReview
        {
            ScanId = scanId,
            RequestedBy = user.UserId,
            Brief = brief.Trim(),
            CreatedAt = clock.GetUtcNow().UtcDateTime
        };
        db.ExpertReviews.Add(review);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return await Mine.Where(r => r.Id == review.Id).ToResponses().SingleAsync(ct);
    }

    public async Task<IReadOnlyList<ExpertReviewResponse>> ListAsync(CancellationToken ct) =>
        await Mine.OrderByDescending(r => r.CreatedAt).ToResponses().ToListAsync(ct);

    public async Task<ExpertReviewDetails> GetAsync(Guid id, CancellationToken ct)
    {
        var review = await Mine.Where(r => r.Id == id).ToResponses().SingleOrDefaultAsync(ct) ?? throw ApiException.NotFound("The review");
        return new ExpertReviewDetails(review, await db.MessagesOfAsync(id, ct));
    }

    public async Task<ExpertReviewDetails> WriteAsync(Guid id, string body, CancellationToken ct)
    {
        var status = await Mine.Where(r => r.Id == id).Select(r => (ExpertReviewStatus?)r.Status).SingleOrDefaultAsync(ct)
            ?? throw ApiException.NotFound("The review");
        if (status == ExpertReviewStatus.Completed)
        {
            throw ApiException.Conflict("This review is completed.");
        }
        await db.AddMessageAsync(id, user.UserId, isFromExpert: false, body, clock.GetUtcNow().UtcDateTime, ct);
        return await GetAsync(id, ct);
    }

    private IQueryable<Domain.Entities.ExpertReview> Mine => db.ExpertReviews.Where(r => r.Scan!.Website!.OrganizationId == user.OrganizationId);
}
