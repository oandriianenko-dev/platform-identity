using Qpi.Facade.Contracts.Exceptions;
using Qpi.Facade.Contracts.Models;

namespace Qpi.Facade.Contracts;

/// <summary>Permission checks and the permission matrix (F-005). Used by <c>[HasPermission]</c> and <c>[HasPlatformPermission]</c>.</summary>
public interface IPermissionFacade
{
    /// <summary>Whether the member's role in the tenant grants the tenant-wide permission. Checked against current data, no caching.</summary>
    Task<bool> HasPermissionAsync(Guid userId, Guid tenantId, string permissionCode, CancellationToken ct);

    /// <summary>Whether the user is a configured <c>platform:admin</c> and so holds the platform-wide permission.</summary>
    Task<bool> HasPlatformPermissionAsync(Guid userId, string permissionCode, CancellationToken ct);

    /// <summary>The current user's role and permission codes in the tenant (every tenant-wide code for <c>quorum:admin</c>).</summary>
    Task<MyPermissionsResponse> GetMyPermissionsAsync(Guid userId, Guid tenantId, CancellationToken ct);

    /// <summary>The tenant-wide permissions a role can contain.</summary>
    Task<IReadOnlyList<PermissionResponse>> GetPermissionCatalogueAsync(CancellationToken ct);

    /// <summary>The tenant's roles with their permissions.</summary>
    Task<IReadOnlyList<RoleResponse>> GetRolesAsync(Guid tenantId, CancellationToken ct);

    /// <exception cref="InvalidRoleException">Bad name or permission codes.</exception>
    /// <exception cref="RoleConflictException">Name taken.</exception>
    Task<RoleResponse> CreateRoleAsync(Guid tenantId, RoleRequest request, CancellationToken ct);

    /// <exception cref="RoleNotFoundException">No such role in this tenant.</exception>
    /// <exception cref="InvalidRoleException">Bad name or permission codes.</exception>
    /// <exception cref="RoleConflictException">System role, or name taken.</exception>
    Task<RoleResponse> UpdateRoleAsync(Guid tenantId, Guid roleId, RoleRequest request, CancellationToken ct);

    /// <exception cref="RoleNotFoundException">No such role in this tenant.</exception>
    /// <exception cref="RoleConflictException">System role, or still assigned to members.</exception>
    Task DeleteRoleAsync(Guid tenantId, Guid roleId, CancellationToken ct);

    /// <exception cref="RoleAssigneeNotFoundException">The user isn't a member of the tenant.</exception>
    /// <exception cref="RoleNotFoundException">No such role in this tenant.</exception>
    /// <exception cref="RoleConflictException">The member is the tenant's last <c>quorum:admin</c>.</exception>
    Task AssignRoleAsync(Guid tenantId, Guid userId, AssignRoleRequest request, CancellationToken ct);
}
