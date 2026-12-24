using Qpi.Identity.Contracts.Models;

namespace Qpi.Identity.Contracts;

/// <summary>The public half of the access-token signing key, for the JWKS endpoint (F-002). Never the private key.</summary>
public interface ISigningKeys
{
    IReadOnlyList<PublicSigningKey> GetPublicKeys();
}
