namespace Penloop.Domain.Organizations;

public class Organization
{
    private readonly List<OrgMember> _members = [];

    private Organization() { }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }

    public IReadOnlyCollection<OrgMember> Members => _members;

    public static Organization Create(string name, Guid ownerUserId, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var org = new Organization
        {
            Id = Guid.CreateVersion7(),
            Name = name.Trim(),
            CreatedAt = now
        };

        // whoever creates the organization owns it
        org._members.Add(new OrgMember(org.Id, ownerUserId, OrgRole.Owner, now));
        return org;
    }
}
