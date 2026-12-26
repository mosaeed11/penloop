using Microsoft.AspNetCore.Identity;

namespace Penloop.Infrastructure.Identity;

// Identity already gives us Email, PasswordHash, TwoFactorEnabled (mfa_enabled)
// and stores the authenticator key (mfa_secret) in user_tokens.
public class ApplicationUser : IdentityUser<Guid>
{
    public ApplicationUser()
    {
        Id = Guid.CreateVersion7();
    }

    public string FullName { get; set; } = null!;
    public DateTimeOffset CreatedAt { get; set; }
}
