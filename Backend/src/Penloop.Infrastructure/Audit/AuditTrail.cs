using System.Text.Json;
using Penloop.Domain.Audit;
using Penloop.Infrastructure.Common;
using Penloop.Infrastructure.Persistence;

namespace Penloop.Infrastructure.Audit;

/// <summary>
/// Adds audit rows to the current unit of work. Nothing is saved here: the row goes to the database
/// in the same SaveChanges (same transaction) as the change it describes, so an action can never
/// happen without its audit row, or the other way round.
/// </summary>
public sealed class AuditTrail(AppDbContext db, ICurrentUser user, TimeProvider clock)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>An action by the signed-in user (or the system when there is none, e.g. a background job).</summary>
    public void Add(string action, string targetType, Guid? targetId, Guid? orgId, object? metadata = null) =>
        Write(user.UserId is null ? ActorType.System : ActorType.User, user.UserId, action, targetType, targetId, orgId, metadata);

    public void AddForWorker(Guid workerId, string action, string targetType, Guid? targetId, Guid? orgId, object? metadata = null) =>
        Write(ActorType.Worker, workerId, action, targetType, targetId, orgId, metadata);

    public void AddForSystem(string action, string targetType, Guid? targetId, Guid? orgId, object? metadata = null) =>
        Write(ActorType.System, null, action, targetType, targetId, orgId, metadata);

    private void Write(ActorType actorType, Guid? actorId, string action, string targetType, Guid? targetId, Guid? orgId, object? metadata) =>
        db.AuditLogs.Add(AuditLog.Record(
            actorType,
            actorId,
            orgId,
            action,
            targetType,
            targetId,
            metadata is null ? null : JsonSerializer.Serialize(metadata, Json),
            actorType == ActorType.User ? user.IpAddress : null,
            clock.GetUtcNow()));
}
