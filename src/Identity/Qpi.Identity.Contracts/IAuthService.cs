using Qpi.Identity.Contracts.Models;

namespace Qpi.Identity.Contracts;

/// <summary>Login and logout (F-002), refresh-token rotation (F-003).</summary>
public interface IAuthService
{
    /// <summary>
    /// Checks the email and password and issues an access token and a refresh token (a new family).
    /// Throws <see cref="InvalidCredentialsException"/> for an unknown email or a wrong password (the same for both),
    /// and <see cref="UserLockedOutException"/> while the account is locked out, even with the right password.
    /// </summary>
    Task<LoginResult> LoginAsync(LoginParameters parameters, CancellationToken ct);

    /// <summary>
    /// Exchanges a valid refresh token for a new access token and a new refresh token in the same family; the presented
    /// token is consumed (F-003). Throws <see cref="InvalidRefreshTokenException"/> for an unknown, expired, revoked or
    /// already consumed token; an already consumed one also revokes its whole family (reuse detection).
    /// </summary>
    Task<LoginResult> RefreshAsync(string refreshToken, CancellationToken ct);

    /// <summary>
    /// Revokes the refresh token if it belongs to the user and is still valid.
    /// Unknown, foreign, expired, consumed or already revoked tokens are ignored.
    /// </summary>
    Task LogoutAsync(Guid userId, string refreshToken, CancellationToken ct);
}
