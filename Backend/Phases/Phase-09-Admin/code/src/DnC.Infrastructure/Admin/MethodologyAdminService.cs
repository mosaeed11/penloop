using DnC.Application.Admin;
using DnC.Application.Common;
using DnC.Domain.Methodology;
using DnC.Infrastructure.Audit;
using DnC.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DnC.Infrastructure.Admin;

/// <summary>
/// Methodology versions: build a draft, add tests, release. A released version is frozen
/// (the domain refuses edits), and new scans always use the latest released one.
/// </summary>
public sealed class MethodologyAdminService(AppDbContext db, ICurrentUser current, AuditTrail audit, TimeProvider clock) : IMethodologyAdminService
{
    public async Task<IReadOnlyList<MethodologyVersionItem>> VersionsAsync(CancellationToken ct) =>
        await db.MethodologyVersions.AsNoTracking()
            .OrderByDescending(v => v.CreatedAt)
            .Select(v => new MethodologyVersionItem(v.Id, v.Version, v.Status,
                db.MethodologyTests.Count(t => t.VersionId == v.Id), v.CreatedAt, v.ReleasedAt))
            .ToListAsync(ct);

    public async Task<Result<MethodologyVersionDetails>> VersionAsync(Guid versionId, CancellationToken ct)
    {
        var version = await db.MethodologyVersions.AsNoTracking().FirstOrDefaultAsync(v => v.Id == versionId, ct);
        if (version is null)
        {
            return Error.NotFound("Methodology version");
        }

        var tests = await db.MethodologyTests.AsNoTracking()
            .Where(t => t.VersionId == versionId)
            .OrderBy(t => t.TestId)
            .Select(t => ToView(t))
            .ToListAsync(ct);
        return new MethodologyVersionDetails(version.Id, version.Version, version.Changelog, version.Status, version.CreatedAt, version.ReleasedAt, tests);
    }

    public async Task<Result<MethodologyVersionDetails>> CreateVersionAsync(CreateMethodologyVersionRequest request, CancellationToken ct)
    {
        if (await db.MethodologyVersions.AnyAsync(v => v.Version == request.Version.Trim(), ct))
        {
            return Error.Conflict("methodology_version_exists", $"Version {request.Version.Trim()} already exists.");
        }
        if (await db.MethodologyVersions.AnyAsync(v => v.Status == MethodologyStatus.Draft, ct))
        {
            // one draft at a time keeps "which version is being prepared" unambiguous
            return Error.Conflict("methodology_draft_exists", "Finish or release the current draft first.");
        }

        var draft = MethodologyVersion.Draft(request.Version, request.Changelog, current.UserId, clock.GetUtcNow());
        db.MethodologyVersions.Add(draft);

        var copied = 0;
        if (request.CopyFrom is { } sourceId)
        {
            if (!await db.MethodologyVersions.AnyAsync(v => v.Id == sourceId, ct))
            {
                return Error.Validation("copyFrom", "That version does not exist.");
            }
            foreach (var test in await db.MethodologyTests.AsNoTracking().Where(t => t.VersionId == sourceId).ToListAsync(ct))
            {
                db.MethodologyTests.Add(test.CopyTo(draft));
                copied++;
            }
        }

        audit.Add("methodology.version_created", "methodology_version", draft.Id, null, new { draft.Version, copyFrom = request.CopyFrom, testsCopied = copied });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsDuplicateKey())
        {
            // either the version name or the one-draft index; tell which
            db.ChangeTracker.Clear();
            return await db.MethodologyVersions.AnyAsync(v => v.Version == request.Version.Trim(), ct)
                ? Error.Conflict("methodology_version_exists", $"Version {request.Version.Trim()} already exists.")
                : Error.Conflict("methodology_draft_exists", "Finish or release the current draft first.");
        }
        return await VersionAsync(draft.Id, ct);
    }

    public async Task<Result<MethodologyVersionDetails>> ReleaseAsync(Guid versionId, CancellationToken ct)
    {
        var version = await db.MethodologyVersions.FirstOrDefaultAsync(v => v.Id == versionId, ct);
        if (version is null)
        {
            return Error.NotFound("Methodology version");
        }

        var tests = await db.MethodologyTests.CountAsync(t => t.VersionId == versionId, ct);
        version.Release(tests, clock.GetUtcNow()); // 409 when already released or empty
        audit.Add("methodology.version_released", "methodology_version", version.Id, null, new { version.Version, tests });
        await db.SaveChangesAsync(ct);
        return await VersionAsync(versionId, ct);
    }

    public async Task<Result<MethodologyTestView>> AddTestAsync(Guid versionId, MethodologyTestRequest r, CancellationToken ct)
    {
        var version = await db.MethodologyVersions.FirstOrDefaultAsync(v => v.Id == versionId, ct);
        if (version is null)
        {
            return Error.NotFound("Methodology version");
        }

        var test = MethodologyTest.Define(version, r.TestId, r.Name, r.Category, r.OwaspMapping, r.Conditions, r.EvidenceRequirements, r.AdvancedOnly);
        db.MethodologyTests.Add(test);
        audit.Add("methodology.test_added", "methodology_test", test.Id, null, new { version.Version, test.TestId });
        return await SaveTestAsync(test, ct);
    }

    public async Task<Result<MethodologyTestView>> UpdateTestAsync(Guid testId, MethodologyTestRequest r, CancellationToken ct)
    {
        var test = await db.MethodologyTests.FirstOrDefaultAsync(t => t.Id == testId, ct);
        if (test is null)
        {
            return Error.NotFound("Methodology test");
        }

        var version = await db.MethodologyVersions.FirstAsync(v => v.Id == test.VersionId, ct);
        test.Update(version, r.TestId, r.Name, r.Category, r.OwaspMapping, r.Conditions, r.EvidenceRequirements, r.AdvancedOnly);
        audit.Add("methodology.test_updated", "methodology_test", test.Id, null, new { version.Version, test.TestId });
        return await SaveTestAsync(test, ct);
    }

    public async Task<Result> DeleteTestAsync(Guid testId, CancellationToken ct)
    {
        var test = await db.MethodologyTests.FirstOrDefaultAsync(t => t.Id == testId, ct);
        if (test is null)
        {
            return Error.NotFound("Methodology test");
        }

        var version = await db.MethodologyVersions.FirstAsync(v => v.Id == test.VersionId, ct);
        version.EnsureEditable();
        db.MethodologyTests.Remove(test);
        audit.Add("methodology.test_removed", "methodology_test", test.Id, null, new { version.Version, test.TestId });
        await db.SaveChangesAsync(ct);
        return Result.Success;
    }

    public async Task<Result> DeleteDraftAsync(Guid versionId, CancellationToken ct)
    {
        var version = await db.MethodologyVersions.FirstOrDefaultAsync(v => v.Id == versionId, ct);
        if (version is null)
        {
            return Error.NotFound("Methodology version");
        }

        version.EnsureEditable(); // scans point at released versions; those stay forever
        db.MethodologyTests.RemoveRange(await db.MethodologyTests.Where(t => t.VersionId == versionId).ToListAsync(ct));
        db.MethodologyVersions.Remove(version);
        audit.Add("methodology.draft_discarded", "methodology_version", version.Id, null, new { version.Version });
        await db.SaveChangesAsync(ct);
        return Result.Success;
    }

    private async Task<Result<MethodologyTestView>> SaveTestAsync(MethodologyTest test, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsDuplicateKey())
        {
            return Error.Conflict("methodology_test_exists", $"{test.TestId} is already in this version.");
        }
        return ToView(test);
    }

    private static MethodologyTestView ToView(MethodologyTest t) =>
        new(t.Id, t.TestId, t.Name, t.Category, t.OwaspMapping, t.Conditions, t.EvidenceRequirements, t.AdvancedOnly);
}
