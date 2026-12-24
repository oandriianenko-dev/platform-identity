namespace Qpi.Identity.Contracts.Exceptions;

/// <summary>The refresh token is unknown, expired, revoked or was already used (F-003 AC 2-4).</summary>
public sealed class InvalidRefreshTokenException() : Exception("The refresh token is invalid, expired or revoked.");
