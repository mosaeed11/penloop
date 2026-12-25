using DnC.Application.Common;
using DnC.Application.Workflow;
using DnC.Infrastructure.Audit;
using DnC.Infrastructure.Identity;
using DnC.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;

namespace DnC.Infrastructure.Workflow;

/// <summary>
/// Confirms an email from the link Identity signed. Sign-in does not require it yet (TBD for the MVP);
/// the account page shows whether it is confirmed.
/// </summary>
public sealed class EmailVerificationService(AppDbContext db, UserManager<ApplicationUser> users, AuditTrail audit) : IEmailVerificationService
{
    public async Task<Result> VerifyAsync(VerifyEmailRequest request, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(request.UserId.ToString());
        if (user is null)
        {
            return Invalid();
        }
        if (user.EmailConfirmed)
        {
            return Result.Success; // the link was opened twice
        }

        var result = await users.ConfirmEmailAsync(user, request.Token);
        if (!result.Succeeded)
        {
            return Invalid();
        }

        audit.AddForSystem("account.email_confirmed", "user", user.Id, null);
        await db.SaveChangesAsync(ct);
        return Result.Success;
    }

    private static Error Invalid() =>
        new(ErrorKind.Validation, "invalid_email_token", "This confirmation link is invalid or has expired. Ask for a new one from your account page.");
}
