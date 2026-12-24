namespace Qpi.Facade.Contracts.Exceptions;

/// <summary>Unknown email or wrong password; deliberately the same for both (401).</summary>
public sealed class InvalidCredentialsException() : Exception("Invalid email or password.");
