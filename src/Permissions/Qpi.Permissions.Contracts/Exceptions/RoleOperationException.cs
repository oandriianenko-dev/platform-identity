namespace Qpi.Permissions.Contracts.Exceptions;

/// <summary>A role operation was refused; <see cref="Error"/> says why.</summary>
public sealed class RoleOperationException(RoleError error, string message) : Exception(message)
{
    public RoleError Error { get; } = error;
}
