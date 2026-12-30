using Microsoft.EntityFrameworkCore;
using Penloop.Api.Common;
using Penloop.Domain.Enums;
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

        return (await ListAsync(ct)).First(r => r.Id == review.Id);
    }

    public async Task<IReadOnlyList<ExpertReviewResponse>> ListAsync(CancellationToken ct) => await db.ExpertReviews
        .Where(r => r.Scan!.Website!.OrganizationId == user.OrganizationId)
        .OrderByDescending(r => r.CreatedAt)
        .Select(r => new ExpertReviewResponse(
            r.Id, r.ScanId, r.Scan!.CycleNumber, r.Scan.WebsiteId, r.Scan.Website!.Domain, r.RequestedByUser!.FullName, r.Brief, r.Status,
            r.FinalNotes, r.CreatedAt))
        .ToListAsync(ct);
}
