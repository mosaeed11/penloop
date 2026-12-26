using Penloop.Domain.Common;

namespace Penloop.Domain.Schedules;

public enum ScheduleFrequency
{
    Daily,
    Weekly,
    Monthly
}

/// <summary>What happened the last time a schedule came due.</summary>
public enum ScheduleRunOutcome
{
    Started,
    Skipped
}

/// <summary>
/// A recurring scan for a project (one schedule per project). When it comes due, the scheduler runs
/// the same ScanStartGuard as the start button, so an expired authorization stops scheduled scans too.
/// </summary>
public class Schedule : IOrgOwned
{
    private Schedule() { }

    public Guid Id { get; private set; }
    public Guid OrgId { get; private set; }
    public Guid ProjectId { get; private set; }
    public ScheduleFrequency Frequency { get; private set; }
    public DateTimeOffset NextRunAt { get; private set; }
    public bool IsActive { get; private set; }
    public Guid CreatedBy { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? LastRunAt { get; private set; }
    public ScheduleRunOutcome? LastRunOutcome { get; private set; }
    public string? LastRunMessage { get; private set; }
    public Guid? LastScanId { get; private set; }

    /// <summary>
    /// Day of the month a monthly schedule runs on. Kept apart from NextRunAt, so a schedule set for the 31st
    /// runs on 28 Feb and then on 31 Mar again, instead of sliding to the 28th for good.
    /// </summary>
    public int AnchorDay { get; private set; }

    public static Schedule Create(Guid orgId, Guid projectId, ScheduleFrequency frequency, DateTimeOffset firstRunAt, Guid createdBy, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(),
        OrgId = orgId,
        ProjectId = projectId,
        Frequency = frequency,
        NextRunAt = firstRunAt > now ? firstRunAt : now,
        AnchorDay = (firstRunAt > now ? firstRunAt : now).Day,
        IsActive = true,
        CreatedBy = createdBy,
        CreatedAt = now
    };

    public static DateTimeOffset NextAfter(DateTimeOffset from, ScheduleFrequency frequency, int anchorDay = 0) => frequency switch
    {
        ScheduleFrequency.Daily => from.AddDays(1),
        ScheduleFrequency.Weekly => from.AddDays(7),
        ScheduleFrequency.Monthly => NextMonth(from, anchorDay > 0 ? anchorDay : from.Day),
        _ => throw new ArgumentOutOfRangeException(nameof(frequency))
    };

    private static DateTimeOffset NextMonth(DateTimeOffset from, int anchorDay)
    {
        var month = new DateTimeOffset(from.Year, from.Month, 1, from.Hour, from.Minute, from.Second, from.Offset).AddMonths(1);
        var day = Math.Min(anchorDay, DateTime.DaysInMonth(month.Year, month.Month));
        return month.AddDays(day - 1);
    }

    public bool IsDue(DateTimeOffset now) => IsActive && NextRunAt <= now;

    public void Change(ScheduleFrequency frequency, DateTimeOffset? nextRunAt, DateTimeOffset now)
    {
        Frequency = frequency;
        if (nextRunAt is not null)
        {
            NextRunAt = nextRunAt > now ? nextRunAt.Value : now;
            AnchorDay = NextRunAt.Day;
        }
    }

    public void Pause() => IsActive = false;

    /// <summary>Resuming never fires the runs missed while paused; it starts from the next slot.</summary>
    public void Resume(DateTimeOffset now)
    {
        IsActive = true;
        while (NextRunAt <= now)
        {
            NextRunAt = NextAfter(NextRunAt, Frequency, AnchorDay);
        }
    }

    /// <summary>
    /// Moves NextRunAt past now. If the server was down for a while, the missed slots
    /// are skipped instead of starting several scans at once.
    /// </summary>
    public void RecordRun(ScheduleRunOutcome outcome, string? message, Guid? scanId, DateTimeOffset now)
    {
        LastRunAt = now;
        LastRunOutcome = outcome;
        LastRunMessage = message is { Length: > 500 } ? message[..500] : message;
        if (scanId is not null)
        {
            LastScanId = scanId;
        }

        while (NextRunAt <= now)
        {
            NextRunAt = NextAfter(NextRunAt, Frequency, AnchorDay);
        }
    }
}
