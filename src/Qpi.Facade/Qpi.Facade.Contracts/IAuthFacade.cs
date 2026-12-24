using Qpi.Facade.Contracts.Exceptions;
using Qpi.Facade.Contracts.Models;

namespace Qpi.Facade.Contracts;

/// <summary>Authentication use cases: login, logout and the public signing keys (F-002), token refresh (F-003).</summary>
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

    /// <summary>
    /// Exchanges a refresh token for a new access token and a new refresh token; the presented one stops working (F-003).
    /// Throws <see cref="InvalidRefreshTokenException"/> for an unknown, expired, revoked or already used token;
    /// an already used one also revokes every token of its login session.
    /// </summary>
    /// <param name="request">The refresh token to exchange.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <returns>The new access token, the new refresh token and the access token's lifetime.</returns>
    Task<LoginResponse> RefreshAsync(RefreshRequest request, CancellationToken ct);

    /// <summary>Revokes the presented refresh token if it belongs to the user and is still valid. Other tokens are ignored.</summary>
    /// <param name="userId">The calling user (<c>sub</c> of the access token).</param>
    /// <param name="request">The refresh token to revoke.</param>
    /// <param name="ct">Cancels the request.</param>
    Task LogoutAsync(Guid userId, LogoutRequest request, CancellationToken ct);

    /// <summary>The public keys that access tokens are signed with, as a JSON Web Key Set. Never the private key.</summary>
    /// <returns>The key set published at <c>/.well-known/jwks.json</c>.</returns>
    JsonWebKeySetResponse GetSigningKeys();
}
