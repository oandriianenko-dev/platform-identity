namespace Qpi.Facade.Contracts.Exceptions;

/// <summary>An account with this email already exists (letter case ignored) → 409.</summary>
public sealed class EmailTakenException() : Exception("An account with this email already exists.");
