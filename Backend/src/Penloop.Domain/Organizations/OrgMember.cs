using Penloop.Domain.Common;

namespace Penloop.Domain.Organizations;

public class OrgMember
{
    private OrgMember() { }

    internal OrgMember(Guid orgId, Guid userId, OrgRole role, DateTimeOffset joinedAt)
    {
        OrgId = orgId;
        UserId = userId;
        Role = role;
        JoinedAt = joinedAt;
    }

    public Guid OrgId { get; private set; }
    public Guid UserId { get; private set; }
    public OrgRole Role { get; private set; }
    public DateTimeOffset JoinedAt { get; private set; }

    public bool CanManage => Role is OrgRole.Owner or OrgRole.Admin;

    /// <summary>Someone accepted an invitation. Only Organization.Create makes an owner.</summary>
    public static OrgMember Join(Guid orgId, Guid userId, OrgRole role, DateTimeOffset now)
    {
        if (role == OrgRole.Owner)
        {
            throw new DomainRuleException("member_owner", "An organization has one owner.");
        }
        return new OrgMember(orgId, userId, role, now);
    }

    /// <summary>Between admin and member only. The owner role can't be given or taken here.</summary>
    public void ChangeRole(OrgRole role)
    {
        if (Role == OrgRole.Owner || role == OrgRole.Owner)
        {
            throw new DomainRuleException("member_owner", "The owner's role can't be changed, and nobody else can become owner.");
        }
        Role = role;
    }
}
