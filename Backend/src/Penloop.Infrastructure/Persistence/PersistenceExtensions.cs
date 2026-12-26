using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Penloop.Infrastructure.Common;

namespace Penloop.Infrastructure.Persistence;

public static class PersistenceExtensions
{
    /// <summary>Count + one page, in two queries. The query must already be ordered.</summary>
    public static async Task<PagedResult<T>> ToPagedAsync<T>(this IQueryable<T> query, PageQuery page, CancellationToken ct)
    {
        var total = await query.CountAsync(ct);
        var items = total == 0
            ? []
            : await query.Skip(page.Skip).Take(page.SafeSize).ToListAsync(ct);
        return new PagedResult<T>(items, page.SafePage, page.SafeSize, total);
    }

    /// <summary>A unique index refused the row (SQL Server errors 2601 and 2627).</summary>
    public static bool IsDuplicateKey(this DbUpdateException ex) =>
        ex.InnerException is SqlException { Number: 2601 or 2627 };
}
