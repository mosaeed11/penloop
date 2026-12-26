using Microsoft.AspNetCore.Identity;

namespace Penloop.Infrastructure.Identity;

// Platform-wide roles only (PlatformAdmin, Expert).
// Roles inside an organization live in org_members.
public class ApplicationRole : IdentityRole<Guid>
{
    public const string PlatformAdmin = "PlatformAdmin";
    public const string Expert = "Expert";

    public ApplicationRole()
    {
        Id = Guid.CreateVersion7();
    }

    public ApplicationRole(string name) : this()
    {
        Name = name;
    }
}
