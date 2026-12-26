namespace Penloop.Domain.Audit;

public enum ActorType
{
    User,
    Worker,
    System
}

/// <summary>
/// One sensitive event: who did what to what, and when. The table is an append-only ledger
/// in SQL Server, so the database itself refuses UPDATE and DELETE and can prove nothing was changed.
/// </summary>
public class AuditLog
{
    private AuditLog() { }

    public Guid Id { get; private set; }
    public DateTimeOffset OccurredAt { get; private set; }
    public ActorType ActorType { get; private set; }
    public Guid? ActorId { get; private set; }
    public Guid? OrgId { get; private set; }

    /// <summary>Dotted name such as "scan.started" or "authorization.revoked".</summary>
    public string Action { get; private set; } = null!;

    public string TargetType { get; private set; } = null!;
    public Guid? TargetId { get; private set; }
    public string? MetadataJson { get; private set; }
    public string? IpAddress { get; private set; }

    public static AuditLog Record(
        ActorType actorType, Guid? actorId, Guid? orgId, string action, string targetType, Guid? targetId,
        string? metadataJson, string? ipAddress, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(),
        OccurredAt = now,
        ActorType = actorType,
        ActorId = actorId,
        OrgId = orgId,
        Action = action,
        TargetType = targetType,
        TargetId = targetId,
        MetadataJson = metadataJson,
        IpAddress = ipAddress
    };
}
