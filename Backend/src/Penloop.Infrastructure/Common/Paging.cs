namespace Penloop.Infrastructure.Common;

/// <summary>
/// ?page=1&amp;pageSize=20 on every list endpoint. Bad values are corrected instead of rejected:
/// page below 1 becomes 1, pageSize is kept between 1 and 100.
/// </summary>
public sealed record PageQuery(int? Page, int? PageSize)
{
    public const int DefaultSize = 20;
    public const int MaxSize = 100;

    /// <summary>Far past any real list, and low enough that (page - 1) * size can't overflow an int.</summary>
    public const int MaxPage = 1_000_000;

    public int SafePage => Math.Clamp(Page ?? 1, 1, MaxPage);
    public int SafeSize => Math.Clamp(PageSize ?? DefaultSize, 1, MaxSize);
    public int Skip => (SafePage - 1) * SafeSize;

    public static readonly PageQuery First = new(1, DefaultSize);
}

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total)
{
    public int TotalPages => PageSize == 0 ? 0 : (int)Math.Ceiling(Total / (double)PageSize);
}
