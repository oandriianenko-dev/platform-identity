using Qpi.Permissions.Contracts.Models;

namespace Qpi.Permissions.Contracts;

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
