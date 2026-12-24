namespace Qpi.Facade.Contracts.Exceptions;

/// <summary>The target user isn't a member of the tenant (404).</summary>
/// <param name="message">What wasn't found.</param>
public sealed class RoleAssigneeNotFoundException(string message) : Exception(message);
