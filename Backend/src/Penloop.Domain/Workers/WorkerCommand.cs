namespace Penloop.Domain.Workers;

/// <summary>
/// The only things anyone can ask a worker to do. A fixed list on purpose: there is no way to send
/// a free-text command, so even a stolen admin account can't run code on a worker.
/// </summary>
public enum WorkerCommandType
{
    StopScan,
    RestartWorker,
    DisableWorker
}

public enum WorkerCommandStatus
{
    Pending,
    Delivered
}

/// <summary>A command waiting for the worker's next heartbeat, which is how it reaches the worker.</summary>
public class WorkerCommand
{
    private WorkerCommand() { }

    public Guid Id { get; private set; }
    public Guid WorkerId { get; private set; }
    public WorkerCommandType Type { get; private set; }
    public Guid? ScanId { get; private set; }
    public Guid? RequestedBy { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public WorkerCommandStatus Status { get; private set; }
    public DateTimeOffset? DeliveredAt { get; private set; }

    public static WorkerCommand Create(Guid workerId, WorkerCommandType type, Guid? scanId, Guid? requestedBy, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(),
        WorkerId = workerId,
        Type = type,
        ScanId = scanId,
        RequestedBy = requestedBy,
        CreatedAt = now,
        Status = WorkerCommandStatus.Pending
    };

    public void MarkDelivered(DateTimeOffset now)
    {
        Status = WorkerCommandStatus.Delivered;
        DeliveredAt = now;
    }
}
