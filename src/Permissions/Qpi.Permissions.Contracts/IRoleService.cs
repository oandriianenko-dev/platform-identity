namespace Qpi.Permissions.Contracts;

/// <summary>A tenant role. <see cref="Permissions"/> holds the effective codes: every tenant-wide code for the system role.</summary>
public sealed record RoleDto(Guid Id, string Name, bool IsSystem, IReadOnlyList<string> Permissions);

public sealed record RoleParameters(string Name, IReadOnlyCollection<string> Permissions);

/// <summary>Tenant roles and role assignment (F-005). Every role is looked up by <c>id</c> and <c>tenant_id</c>.</summary>
public interface IRoleService
{
    Task<IReadOnlyList<RoleDto>> ListAsync(Guid tenantId, CancellationToken ct);

    Task<RoleDto> CreateAsync(Guid tenantId, RoleParameters parameters, CancellationToken ct);

    Task<RoleDto> UpdateAsync(Guid tenantId, Guid roleId, RoleParameters parameters, CancellationToken ct);

    Task DeleteAsync(Guid tenantId, Guid roleId, CancellationToken ct);

    /// <summary>Replaces the member's role. The caller checks that the user is a member of the tenant.</summary>
    Task AssignAsync(Guid tenantId, Guid userId, Guid roleId, CancellationToken ct);
}

public enum RoleError
{
    /// <summary>No role with this ID in this tenant.</summary>
    NotFound,

    /// <summary>The request breaks a rule: name length, reserved prefix, unknown or platform-wide code.</summary>
    Invalid,

    NameTaken,

    /// <summary><c>quorum:admin</c> can't be edited, renamed or deleted.</summary>
    SystemRole,

    InUse,

    /// <summary>The change would leave the tenant without a <c>quorum:admin</c>.</summary>
    LastAdmin,
}

/// <summary>A role operation was refused; <see cref="Error"/> says why.</summary>
public sealed class RoleOperationException(RoleError error, string message) : Exception(message)
{
    public RoleError Error { get; } = error;
}
