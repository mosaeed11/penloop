namespace Penloop.Domain.Workers;

public enum WorkerState
{
    Online,
    Offline,
    Disabled
}

/// <summary>
/// A machine that runs scans. It never touches the database: it talks to /internal/* with its API key,
/// and only the SHA-256 of that key is stored here.
/// </summary>
public class Worker
{
    public const int NameMaxLength = 100;

    private Worker() { }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;
    public string ApiKeyHash { get; private set; } = null!;

    /// <summary>First characters of the key, so an admin can tell keys apart without seeing them.</summary>
    public string ApiKeyPrefix { get; private set; } = null!;

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? LastHeartbeatAt { get; private set; }
    public int? Load { get; private set; }
    public double? CpuPercent { get; private set; }
    public int? MemoryMb { get; private set; }
    public string? Version { get; private set; }
    public Guid? CurrentScanId { get; private set; }
    public DateTimeOffset? DisabledAt { get; private set; }

    public static Worker Register(string name, string apiKeyHash, string apiKeyPrefix, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new Worker
        {
            Id = Guid.CreateVersion7(),
            Name = name.Trim(),
            ApiKeyHash = apiKeyHash,
            ApiKeyPrefix = apiKeyPrefix,
            CreatedAt = now
        };
    }

    public WorkerState StateAt(DateTimeOffset now, TimeSpan offlineAfter) =>
        DisabledAt is not null ? WorkerState.Disabled
        : LastHeartbeatAt is { } seen && now - seen <= offlineAfter ? WorkerState.Online
        : WorkerState.Offline;

    public void Heartbeat(int? load, double? cpuPercent, int? memoryMb, string? version, Guid? currentScanId, DateTimeOffset now)
    {
        LastHeartbeatAt = now;
        Load = load is null ? null : Math.Clamp(load.Value, 0, 100);
        CpuPercent = cpuPercent is null ? null : Math.Clamp(cpuPercent.Value, 0, 100);
        MemoryMb = memoryMb is null ? null : Math.Max(0, memoryMb.Value);
        Version = version is { Length: > 50 } ? version[..50] : version;
        CurrentScanId = currentScanId;
    }

    public void AssignScan(Guid scanId) => CurrentScanId = scanId;

    public void ReleaseScan(Guid scanId)
    {
        if (CurrentScanId == scanId)
        {
            CurrentScanId = null;
        }
    }

    public void Disable(DateTimeOffset now) => DisabledAt ??= now;

    public void Enable() => DisabledAt = null;

    public void RotateKey(string apiKeyHash, string apiKeyPrefix)
    {
        ApiKeyHash = apiKeyHash;
        ApiKeyPrefix = apiKeyPrefix;
    }
}
