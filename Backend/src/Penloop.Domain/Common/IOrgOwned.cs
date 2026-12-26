namespace Penloop.Domain.Common;

/// <summary>
/// A row that belongs to one client organization. The database context adds a filter on
/// <see cref="OrgId"/> to every such table, so one organization can never read another's data.
/// </summary>
public interface IOrgOwned
{
    Guid OrgId { get; }
}
