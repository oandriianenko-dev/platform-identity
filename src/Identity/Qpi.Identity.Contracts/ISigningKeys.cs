namespace Qpi.Identity.Contracts;

/// <summary>The public half of the access-token signing key, for the JWKS endpoint (F-002). Never the private key.</summary>
public interface ISigningKeys
{
    IReadOnlyList<PublicSigningKey> GetPublicKeys();
}

/// <summary>An RSA public key as a JWK (RFC 7517). <paramref name="N"/> and <paramref name="E"/> are base64url.</summary>
public sealed record PublicSigningKey(string Kty, string Use, string Alg, string Kid, string N, string E);
