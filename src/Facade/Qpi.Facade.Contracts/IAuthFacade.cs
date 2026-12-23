using System.ComponentModel.DataAnnotations;

namespace Qpi.Facade.Contracts;

/// <summary>Authentication use cases: login, logout and the public signing keys (F-002).</summary>
public interface IAuthFacade
{
    /// <summary>
    /// Logs the user in and issues an access token and a refresh token.
    /// Throws <see cref="InvalidCredentialsException"/> (unknown email or wrong password) or <see cref="AccountLockedException"/>.
    /// </summary>
    /// <param name="request">The email and password.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <returns>The access token, the refresh token and the access token's lifetime.</returns>
    Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken ct);

    /// <summary>Revokes the presented refresh token if it belongs to the user. Other tokens are ignored.</summary>
    /// <param name="userId">The calling user (<c>sub</c> of the access token).</param>
    /// <param name="request">The refresh token to revoke.</param>
    /// <param name="ct">Cancels the request.</param>
    Task LogoutAsync(Guid userId, LogoutRequest request, CancellationToken ct);

    /// <summary>The public keys that access tokens are signed with, as a JSON Web Key Set. Never the private key.</summary>
    /// <returns>The key set published at <c>/.well-known/jwks.json</c>.</returns>
    JsonWebKeySetResponse GetSigningKeys();
}

/// <summary>Body of <c>POST /api/v1/auth/login</c>.</summary>
/// <param name="Email">The account's email (letter case ignored). Required.</param>
/// <param name="Password">The account's password. Required.</param>
public sealed record LoginRequest([Required] string Email, [Required] string Password);

/// <summary>The tokens issued by login.</summary>
/// <param name="AccessToken">RS256-signed JWT identifying only the user (<c>sub</c>), valid 10 minutes.</param>
/// <param name="RefreshToken">Opaque token, valid 7 days, for <c>POST /api/v1/auth/refresh</c> and logout.</param>
/// <param name="ExpiresIn">Lifetime of the access token in seconds.</param>
public sealed record LoginResponse(string AccessToken, string RefreshToken, int ExpiresIn);

/// <summary>Body of <c>POST /api/v1/auth/logout</c>.</summary>
/// <param name="RefreshToken">The refresh token to revoke. Required.</param>
public sealed record LogoutRequest([Required] string RefreshToken);

/// <summary>A JSON Web Key Set (RFC 7517).</summary>
/// <param name="Keys">The public signing keys.</param>
public sealed record JsonWebKeySetResponse(IReadOnlyList<JsonWebKeyResponse> Keys);

/// <summary>An RSA public key as a JSON Web Key (RFC 7517, RFC 7518).</summary>
/// <param name="Kty">Key type: <c>RSA</c>.</param>
/// <param name="Use">Public key use: <c>sig</c>.</param>
/// <param name="Alg">Algorithm: <c>RS256</c>.</param>
/// <param name="Kid">Key ID, matching the <c>kid</c> header of the access tokens.</param>
/// <param name="N">RSA modulus, base64url.</param>
/// <param name="E">RSA public exponent, base64url.</param>
public sealed record JsonWebKeyResponse(string Kty, string Use, string Alg, string Kid, string N, string E);

/// <summary>Unknown email or wrong password; deliberately the same for both (401).</summary>
public sealed class InvalidCredentialsException() : Exception("Invalid email or password.");

/// <summary>Too many failed logins: the account is locked until <see cref="LockoutEnd"/> (423).</summary>
/// <param name="lockoutEnd">When login is allowed again.</param>
public sealed class AccountLockedException(DateTimeOffset lockoutEnd)
    : Exception("The account is temporarily locked after too many failed logins. Try again later.")
{
    /// <summary>When login is allowed again.</summary>
    public DateTimeOffset LockoutEnd { get; } = lockoutEnd;
}
