namespace Penloop.Domain.Accounts;

public class UserLegalAcceptance
{
    private UserLegalAcceptance() { }

    public Guid UserId { get; private set; }
    public Guid LegalVersionId { get; private set; }
    public DateTimeOffset AcceptedAt { get; private set; }
    public string? IpAddress { get; private set; }

    public static UserLegalAcceptance Accept(Guid userId, Guid legalVersionId, string? ipAddress, DateTimeOffset now) =>
        new() { UserId = userId, LegalVersionId = legalVersionId, IpAddress = ipAddress, AcceptedAt = now };
}
