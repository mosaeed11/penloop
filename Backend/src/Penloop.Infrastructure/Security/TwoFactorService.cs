using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Penloop.Domain.Entities;

namespace Penloop.Infrastructure.Security;

/// <summary>TOTP codes from an authenticator app (RFC 6238: SHA-1, 30 seconds, 6 digits) and recovery codes.</summary>
public sealed class TwoFactorService(SecretProtector protector, TimeProvider clock)
{
    private const string Base32 = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
    private const int RecoveryCodeCount = 8;

    /// <summary>Starts the setup. The user has to confirm one code before 2FA is on.</summary>
    public (string Secret, string QrCodeUri) StartSetup(User user)
    {
        var secret = ToBase32(RandomNumberGenerator.GetBytes(20));
        user.TwoFactorSecret = protector.Protect(secret);
        user.TwoFactorLastStep = null;

        var label = Uri.EscapeDataString($"PenLoop:{user.Email}");
        return (secret, $"otpauth://totp/{label}?secret={secret}&issuer=PenLoop&algorithm=SHA1&digits=6&period=30");
    }

    /// <summary>Checks a code and marks it as used on the user. The caller saves.</summary>
    public bool VerifyCode(User user, string? code)
    {
        if (user.TwoFactorSecret is null || code is null)
        {
            return false;
        }

        code = code.Replace(" ", "");
        var secret = FromBase32(protector.Unprotect(user.TwoFactorSecret));
        var current = clock.GetUtcNow().ToUnixTimeSeconds() / 30;

        // one step back and one ahead, for a phone clock that is a little off
        for (var step = current - 1; step <= current + 1; step++)
        {
            if (step > (user.TwoFactorLastStep ?? 0) && Same(Code(secret, step), code))
            {
                user.TwoFactorLastStep = step;
                return true;
            }
        }

        return false;
    }

    public IReadOnlyList<string> CreateRecoveryCodes(User user)
    {
        var codes = Enumerable.Range(0, RecoveryCodeCount)
            .Select(_ => ToBase32(RandomNumberGenerator.GetBytes(10)))
            .Select(c => $"{c[..4]}-{c[4..8]}-{c[8..12]}-{c[12..]}")
            .ToList();
        user.TwoFactorRecoveryCodes = JsonSerializer.Serialize(codes.Select(HashRecoveryCode));
        return codes;
    }

    /// <summary>Uses up one recovery code. The caller saves.</summary>
    public bool UseRecoveryCode(User user, string? code)
    {
        if (string.IsNullOrWhiteSpace(code) || user.TwoFactorRecoveryCodes is null)
        {
            return false;
        }

        var hashes = JsonSerializer.Deserialize<List<string>>(user.TwoFactorRecoveryCodes)!;
        if (!hashes.Remove(HashRecoveryCode(code)))
        {
            return false;
        }

        user.TwoFactorRecoveryCodes = JsonSerializer.Serialize(hashes);
        return true;
    }

    public static int RecoveryCodesLeft(User user) =>
        user.TwoFactorRecoveryCodes is null ? 0 : JsonSerializer.Deserialize<List<string>>(user.TwoFactorRecoveryCodes)!.Count;

    public static void Disable(User user)
    {
        user.TwoFactorEnabled = false;
        user.TwoFactorSecret = null;
        user.TwoFactorLastStep = null;
        user.TwoFactorRecoveryCodes = null;
    }

    public static string Code(byte[] secret, long step)
    {
        Span<byte> counter = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(counter, step);
        var hash = HMACSHA1.HashData(secret, counter);
        var offset = hash[^1] & 0x0F;
        var number = BinaryPrimitives.ReadInt32BigEndian(hash.AsSpan(offset, 4)) & 0x7FFFFFFF;
        return (number % 1_000_000).ToString("D6");
    }

    public static byte[] FromBase32(string text)
    {
        var bytes = new List<byte>();
        int buffer = 0, bits = 0;
        foreach (var c in text)
        {
            buffer = (buffer << 5) | Base32.IndexOf(c);
            bits += 5;
            if (bits >= 8)
            {
                bits -= 8;
                bytes.Add((byte)(buffer >> bits));
                buffer &= (1 << bits) - 1;
            }
        }
        return bytes.ToArray();
    }

    private static string ToBase32(byte[] bytes)
    {
        var text = new StringBuilder();
        int buffer = 0, bits = 0;
        foreach (var b in bytes)
        {
            buffer = (buffer << 8) | b;
            bits += 8;
            while (bits >= 5)
            {
                bits -= 5;
                text.Append(Base32[(buffer >> bits) & 31]);
            }
            buffer &= (1 << bits) - 1;
        }
        return text.ToString();
    }

    private static string HashRecoveryCode(string code) =>
        SecretHasher.Hash(code.Replace("-", "").Replace(" ", "").ToUpperInvariant());

    private static bool Same(string a, string b) =>
        CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(a), Encoding.UTF8.GetBytes(b));
}
