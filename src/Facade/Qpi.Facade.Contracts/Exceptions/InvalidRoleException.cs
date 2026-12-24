namespace Qpi.Facade.Contracts.Exceptions;

/// <summary>Bad role name or permission codes (400).</summary>
/// <param name="message">Which rule the request breaks.</param>
public sealed class InvalidRoleException(string message) : Exception(message);
