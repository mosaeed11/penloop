namespace Penloop.Domain.ExpertReviews;

public enum MessageSenderRole
{
    Client,
    Expert,
    Admin
}

/// <summary>A message between the client and the expert on a request.</summary>
public class ExpertRequestMessage
{
    public const int BodyMaxLength = 4000;

    private ExpertRequestMessage() { }

    public Guid Id { get; private set; }
    public Guid RequestId { get; private set; }
    public Guid SenderId { get; private set; }
    public MessageSenderRole SenderRole { get; private set; }
    public string Body { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }

    public static ExpertRequestMessage Write(Guid requestId, Guid senderId, MessageSenderRole role, string body, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(body);
        return new ExpertRequestMessage
        {
            Id = Guid.CreateVersion7(),
            RequestId = requestId,
            SenderId = senderId,
            SenderRole = role,
            Body = body.Trim(),
            CreatedAt = now
        };
    }
}
