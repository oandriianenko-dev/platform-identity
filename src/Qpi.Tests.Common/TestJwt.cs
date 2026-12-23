using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Qpi.Tests.Common;

/// <summary>
/// The RSA key the test host validates with, and a way to mint access tokens directly,
/// so tests of tenant and permission endpoints don't depend on the login flow.
/// </summary>
public static class TestJwt
{
    public const string Issuer = "platform-identity-tests";
    public const string Audience = "quorum-platform-tests";

    private static readonly RSA Rsa = RSA.Create(2048);

    public static string PrivateKeyPem { get; } = Rsa.ExportRSAPrivateKeyPem();

    /// <summary>An access token for the user, shaped like F-002's: only <c>sub</c>, <c>jti</c> and the standard claims.</summary>
    public static string For(Guid userId, DateTimeOffset now, TimeSpan? lifetime = null)
    {
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = Audience,
            Subject = new ClaimsIdentity([new Claim("sub", userId.ToString()), new Claim("jti", Guid.NewGuid().ToString())]),
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = now.Add(lifetime ?? TimeSpan.FromMinutes(10)).UtcDateTime,
            SigningCredentials = new SigningCredentials(new RsaSecurityKey(Rsa), SecurityAlgorithms.RsaSha256),
        };
        return new JsonWebTokenHandler().CreateToken(descriptor);
    }
}
