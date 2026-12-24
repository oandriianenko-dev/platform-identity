namespace Qpi.Facade.Contracts.Exceptions;

/// <summary>System role, name taken, role in use, or last <c>quorum:admin</c> (409).</summary>
/// <param name="message">Why the change conflicts.</param>
public sealed class RoleConflictException(string message) : Exception(message);
