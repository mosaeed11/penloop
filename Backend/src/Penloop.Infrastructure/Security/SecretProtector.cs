using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace Penloop.Infrastructure.Security;

public sealed class EncryptionOptions
{
    /// <summary>32 random bytes in base64. Changing it makes every stored 2FA secret unreadable.</summary>
    public string Key { get; set; } = "";

    public bool IsValid()
    {
        var buffer = new byte[64];
        return Convert.TryFromBase64String(Key, buffer, out var length) && length == 32;
    }
}

/// <summary>Encrypts what the server must be able to read back, like the 2FA secret (AES-256-GCM).</summary>
public sealed class SecretProtector(IOptions<EncryptionOptions> options)
{
    private const int NonceSize = 12;
    private const int TagSize = 16;

    private readonly byte[] _key = Convert.FromBase64String(options.Value.Key);

    public string Protect(string text)
    {
        var plain = Encoding.UTF8.GetBytes(text);
        var output = new byte[NonceSize + TagSize + plain.Length];
        var nonce = output.AsSpan(0, NonceSize);
        RandomNumberGenerator.Fill(nonce);

        using var aes = new AesGcm(_key, TagSize);
        aes.Encrypt(nonce, plain, output.AsSpan(NonceSize + TagSize), output.AsSpan(NonceSize, TagSize));
        return Convert.ToBase64String(output);
    }

    public string Unprotect(string text)
    {
        var input = Convert.FromBase64String(text);
        var plain = new byte[input.Length - NonceSize - TagSize];

        using var aes = new AesGcm(_key, TagSize);
        aes.Decrypt(input.AsSpan(0, NonceSize), input.AsSpan(NonceSize + TagSize), input.AsSpan(NonceSize, TagSize), plain);
        return Encoding.UTF8.GetString(plain);
    }
}
