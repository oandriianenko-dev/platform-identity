using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Qpi.Identity.Contracts;
using Qpi.Identity.Contracts.Models;
using Qpi.Identity.Services.Settings;

namespace Qpi.Identity.Services.Tokens;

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
