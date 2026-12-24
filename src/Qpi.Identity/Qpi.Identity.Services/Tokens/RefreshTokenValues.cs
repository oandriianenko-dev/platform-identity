using System.Buffers.Text;
using System.Security.Cryptography;

namespace Qpi.Identity.Services.Tokens;

/// <summary>Raw refresh tokens and their stored hashes (F-003: SHA-256 of a 256-bit random value).</summary>
internal static class RefreshTokenValues
{
    private const int ByteLength = 32;

    /// <summary>A new token (base64url, given to the client once) and its hash (stored).</summary>
    public static (string Token, string Hash) Generate()
    {
        var bytes = RandomNumberGenerator.GetBytes(ByteLength);
        return (Base64Url.EncodeToString(bytes), Hash(bytes));
    }

    /// <summary>The hash of a presented token, or <c>null</c> if it can't be one of ours.</summary>
    public static string? TryHash(string token)
    {
        if (Base64Url.GetMaxDecodedLength(token.Length) < ByteLength || token.Length > Base64Url.GetEncodedLength(ByteLength))
            return null;
        try
        {
            var bytes = Base64Url.DecodeFromChars(token);
            return bytes.Length == ByteLength ? Hash(bytes) : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
}
