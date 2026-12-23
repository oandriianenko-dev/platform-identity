using System.Buffers.Text;
using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Qpi.Identity.Contracts;

namespace Qpi.Identity.Services;

/// <summary>Configuration section <c>Jwt</c>. The key comes from Parameter Store in AWS and <c>appsettings.Local.json</c> locally (F-002).</summary>
internal sealed class JwtOptions
{
    public const string Section = "Jwt";

    public string? Issuer { get; set; }
    public string? Audience { get; set; }

    /// <summary>The RSA private key (PEM). Never logged or published.</summary>
    public string? SigningKeyPem { get; set; }
}

/// <summary>Token lifetimes (F-002 decision 6).</summary>
internal static class TokenLifetimes
{
    public static readonly TimeSpan AccessToken = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan RefreshToken = TimeSpan.FromDays(7);
}

/// <summary>
/// The RS256 signing key from <c>Jwt:SigningKeyPem</c>. The <c>kid</c> is the RFC 7638 thumbprint of the public key,
/// so it changes only when the key does. Only the public half leaves this class.
/// </summary>
internal sealed class SigningKey : ISigningKeys
{
    public SigningKey(IOptions<JwtOptions> options)
    {
        var pem = options.Value.SigningKeyPem;
        if (string.IsNullOrWhiteSpace(pem))
            throw new InvalidOperationException("Jwt:SigningKeyPem is missing. Locally, put a generated RSA key in appsettings.Local.json.");

        var rsa = RSA.Create();
        rsa.ImportFromPem(pem);

        var publicJwk = JsonWebKeyConverter.ConvertFromRSASecurityKey(new RsaSecurityKey(rsa.ExportParameters(includePrivateParameters: false)));
        var kid = Base64UrlEncoder.Encode(publicJwk.ComputeJwkThumbprint());

        Credentials = new SigningCredentials(new RsaSecurityKey(rsa) { KeyId = kid }, SecurityAlgorithms.RsaSha256);
        PublicKey = new PublicSigningKey("RSA", "sig", SecurityAlgorithms.RsaSha256, kid, publicJwk.N, publicJwk.E);
    }

    public SigningCredentials Credentials { get; }

    public PublicSigningKey PublicKey { get; }

    public IReadOnlyList<PublicSigningKey> GetPublicKeys() => [PublicKey];
}

/// <summary>Access tokens (F-002): RS256, claims <c>sub</c>, <c>iss</c>, <c>aud</c>, <c>exp</c>, <c>iat</c>, <c>jti</c> only. No tenant, roles or permissions.</summary>
internal sealed class AccessTokenIssuer(SigningKey key, IOptions<JwtOptions> options, TimeProvider clock)
{
    // Default times would add nbf and read the real clock; iat and exp are set from TimeProvider instead.
    private static readonly JsonWebTokenHandler Handler = new() { SetDefaultTimesOnTokenCreation = false };

    public int ExpiresInSeconds => (int)TokenLifetimes.AccessToken.TotalSeconds;

    public string Issue(Guid userId)
    {
        var now = clock.GetUtcNow();
        return Handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = options.Value.Issuer,
            Audience = options.Value.Audience,
            Claims = new Dictionary<string, object>
            {
                [JwtRegisteredClaimNames.Sub] = userId.ToString(),
                [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString(),
            },
            IssuedAt = now.UtcDateTime,
            Expires = now.Add(TokenLifetimes.AccessToken).UtcDateTime,
            SigningCredentials = key.Credentials,
        });
    }
}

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
