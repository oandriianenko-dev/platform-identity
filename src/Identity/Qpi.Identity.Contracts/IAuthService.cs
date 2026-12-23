namespace Qpi.Identity.Contracts;

/// <summary>Login and logout (F-002). Refresh-token rotation is F-003.</summary>
public interface IAuthService
{
    /// <summary>
    /// Checks the email and password and issues an access token and a refresh token (a new family).
    /// Throws <see cref="InvalidCredentialsException"/> for an unknown email or a wrong password (the same for both),
    /// and <see cref="UserLockedOutException"/> while the account is locked out, even with the right password.
    /// </summary>
    Task<LoginResult> LoginAsync(LoginParameters parameters, CancellationToken ct);

    /// <summary>Revokes the refresh token if it belongs to the user. Unknown, foreign or already revoked tokens are ignored.</summary>
    Task LogoutAsync(Guid userId, string refreshToken, CancellationToken ct);
}

public sealed record LoginParameters(string Email, string Password);

/// <param name="ExpiresIn">Access token lifetime in seconds.</param>
public sealed record LoginResult(string AccessToken, string RefreshToken, int ExpiresIn);

/// <summary>Unknown email or wrong password. Deliberately doesn't say which (F-002 AC 2).</summary>
public sealed class InvalidCredentialsException() : Exception("Invalid email or password.");

/// <summary>Too many failed logins: refused until <see cref="LockoutEnd"/> (F-002 AC 8).</summary>
public sealed class UserLockedOutException(DateTimeOffset lockoutEnd) : Exception("The account is temporarily locked.")
{
    public DateTimeOffset LockoutEnd { get; } = lockoutEnd;
}
