using System.Security.Cryptography;
using System.Text;

namespace Penloop.Infrastructure.Security;

/// <summary>Random tokens (refresh, invitation, recovery). Only the hash is ever stored.</summary>
public static class SecretHasher
{
    public static string NewToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();

    /// <summary>A plain SHA-256 is enough here because the input is random. Passwords use PasswordHasher instead.</summary>
    public static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();
}
