namespace Qpi.Facade.Contracts.Models;

/// <summary>An RSA public key as a JSON Web Key (RFC 7517, RFC 7518).</summary>
/// <param name="Kty">Key type: <c>RSA</c>.</param>
/// <param name="Use">Public key use: <c>sig</c>.</param>
/// <param name="Alg">Algorithm: <c>RS256</c>.</param>
/// <param name="Kid">Key ID, matching the <c>kid</c> header of the access tokens.</param>
/// <param name="N">RSA modulus, base64url.</param>
/// <param name="E">RSA public exponent, base64url.</param>
public sealed record JsonWebKeyResponse(string Kty, string Use, string Alg, string Kid, string N, string E);
