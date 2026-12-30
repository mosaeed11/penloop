namespace Penloop.Domain.Entities;

public class ExpertReviewMessage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ReviewId { get; set; }

    /// <summary>Null when the author's account was removed.</summary>
    public Guid? AuthorId { get; set; }

    public bool IsFromExpert { get; set; }
    public required string Body { get; set; }
    public DateTime CreatedAt { get; set; }

    public User? Author { get; set; }
}
