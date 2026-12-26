using Microsoft.AspNetCore.DataProtection;

namespace Penloop.Api.Features.Auth;

/// <summary>
/// The short-lived ticket between "password was right" and "MFA code was right".
/// It is encrypted and signed with Data Protection, so the browser can carry it
/// but cannot read or change it. Nothing is stored in the database.
/// </summary>
public sealed class MfaLoginTokens(IDataProtectionProvider provider)
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    private readonly ITimeLimitedDataProtector _protector =
        provider.CreateProtector("Penloop.Auth.MfaLogin").ToTimeLimitedDataProtector();

    // The security stamp is part of the ticket: if the password changes
    // during those 5 minutes, the old ticket stops working.
    public string Create(Guid userId, string securityStamp) =>
        _protector.Protect($"{userId:N}|{securityStamp}", Lifetime);

    public bool TryRead(string token, out Guid userId, out string securityStamp)
    {
        userId = Guid.Empty;
        securityStamp = "";
        try
        {
            var parts = _protector.Unprotect(token).Split('|', 2);
            if (parts.Length != 2 || !Guid.TryParseExact(parts[0], "N", out userId))
            {
                return false;
            }
            securityStamp = parts[1];
            return true;
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            // expired, tampered with, or not ours
            return false;
        }
    }
}
