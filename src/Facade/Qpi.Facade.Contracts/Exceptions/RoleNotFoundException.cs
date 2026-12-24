namespace Qpi.Facade.Contracts.Exceptions;

/// <summary>The role doesn't exist in the route's tenant (404).</summary>
/// <param name="message">What wasn't found.</param>
public sealed class RoleNotFoundException(string message) : Exception(message);
