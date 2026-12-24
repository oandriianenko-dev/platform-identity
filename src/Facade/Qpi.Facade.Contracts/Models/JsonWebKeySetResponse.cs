namespace Qpi.Facade.Contracts.Models;

/// <summary>A JSON Web Key Set (RFC 7517).</summary>
/// <param name="Keys">The public signing keys.</param>
public sealed record JsonWebKeySetResponse(IReadOnlyList<JsonWebKeyResponse> Keys);
