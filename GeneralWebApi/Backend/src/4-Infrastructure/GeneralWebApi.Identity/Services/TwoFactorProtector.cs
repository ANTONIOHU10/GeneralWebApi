using System.Security.Cryptography;
using System.Text;
using GeneralWebApi.Identity.Configuration;
using Microsoft.Extensions.Options;

namespace GeneralWebApi.Identity.Services;

/// <summary>
/// Encrypts the keys of the authenticator apps and the token between the two steps of a login.
/// The key comes from TWO_FACTOR_SECRET, or from the JWT secret when that is not set: after a change
/// of the one in use, the stored keys cannot be read and an admin must reset the affected users.
/// </summary>
public class TwoFactorProtector
{
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private readonly byte[] _encryptionKey;
    private readonly byte[] _hashKey;

    public TwoFactorProtector(IOptions<JwtSettings> jwtSettings)
        : this(FirstSet(
            Environment.GetEnvironmentVariable("TWO_FACTOR_SECRET"),
            Environment.GetEnvironmentVariable("JWT_SECRET"),
            jwtSettings.Value.SecretKey))
    {
    }

    public TwoFactorProtector(string secret)
    {
        var key = Encoding.UTF8.GetBytes(secret);
        _encryptionKey = HKDF.DeriveKey(HashAlgorithmName.SHA256, key, 32, info: "two-factor encryption"u8.ToArray());
        _hashKey = HKDF.DeriveKey(HashAlgorithmName.SHA256, key, 32, info: "two-factor recovery codes"u8.ToArray());
    }

    private static string FirstSet(params string?[] values) =>
        values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))
        ?? throw new InvalidOperationException("No secret is configured for two-factor authentication");

    /// <param name="data">What to encrypt</param>
    /// <param name="purpose">The result can only be decrypted with the same purpose</param>
    public string Encrypt(byte[] data, string purpose)
    {
        var result = new byte[NonceSize + TagSize + data.Length];
        var nonce = result.AsSpan(0, NonceSize);
        RandomNumberGenerator.Fill(nonce);
        using var aes = new AesGcm(_encryptionKey, TagSize);
        aes.Encrypt(nonce, data, result.AsSpan(NonceSize + TagSize), result.AsSpan(NonceSize, TagSize), Encoding.UTF8.GetBytes(purpose));
        return Convert.ToBase64String(result);
    }

    /// <summary>Null when the text was changed, or encrypted with another key or purpose</summary>
    public byte[]? Decrypt(string text, string purpose)
    {
        try
        {
            var bytes = Convert.FromBase64String(text);
            if (bytes.Length < NonceSize + TagSize) return null;
            var data = new byte[bytes.Length - NonceSize - TagSize];
            using var aes = new AesGcm(_encryptionKey, TagSize);
            aes.Decrypt(bytes.AsSpan(0, NonceSize), bytes.AsSpan(NonceSize + TagSize), bytes.AsSpan(NonceSize, TagSize), data, Encoding.UTF8.GetBytes(purpose));
            return data;
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException)
        {
            return null;
        }
    }

    public string Hash(string text) =>
        Convert.ToBase64String(HMACSHA256.HashData(_hashKey, Encoding.UTF8.GetBytes(text)));
}
