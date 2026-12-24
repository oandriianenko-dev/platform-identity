namespace Qpi.Identity.Contracts.Models;

/// <summary>An RSA public key as a JWK (RFC 7517). <paramref name="N"/> and <paramref name="E"/> are base64url.</summary>
public sealed record PublicSigningKey(string Kty, string Use, string Alg, string Kid, string N, string E);
