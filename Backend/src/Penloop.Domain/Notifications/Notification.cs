namespace Penloop.Domain.Notifications;

public enum NotificationType
{
    ScanCompleted,
    ScanFailed,
    RegressionFound,
    ScheduledScanSkipped,
    ReportReady,
    ExpertAssigned,
    ExpertMessage,
    ExpertReviewCompleted,
    ExpertReviewRequested
}

/// <summary>
/// An in-app notification for one user. In-app only in the MVP, as the spec says;
/// email or Slack can be added later without changing this table.
/// </summary>
public class Notification
{
    private Notification() { }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public NotificationType Type { get; private set; }
    public string Title { get; private set; } = null!;

    /// <summary>Ids the client needs to build a link, e.g. {"scanId": "..."}. JSON.</summary>
    public string? PayloadJson { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ReadAt { get; private set; }

    public static Notification Create(Guid userId, NotificationType type, string title, string? payloadJson, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(),
        UserId = userId,
        Type = type,
        Title = title.Length > 200 ? title[..200] : title,
        PayloadJson = payloadJson,
        CreatedAt = now
    };

    public void MarkRead(DateTimeOffset now) => ReadAt ??= now;
}
