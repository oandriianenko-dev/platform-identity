namespace Qpi.Facade.Contracts.Exceptions;

/// <summary>The refresh token is unknown, expired, revoked or was already used (401).</summary>
public sealed class InvalidRefreshTokenException() : Exception("The refresh token is invalid, expired or revoked. Log in again.");
