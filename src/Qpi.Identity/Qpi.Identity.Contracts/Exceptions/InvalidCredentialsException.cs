namespace Qpi.Identity.Contracts.Exceptions;

/// <summary>Unknown email or wrong password. Deliberately doesn't say which (F-002 AC 2).</summary>
public sealed class InvalidCredentialsException() : Exception("Invalid email or password.");
