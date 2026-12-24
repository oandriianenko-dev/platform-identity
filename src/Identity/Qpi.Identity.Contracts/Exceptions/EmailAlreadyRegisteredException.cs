namespace Qpi.Identity.Contracts.Exceptions;

/// <summary>An account with this email already exists (letter case ignored).</summary>
public sealed class EmailAlreadyRegisteredException() : Exception("An account with this email already exists.");
