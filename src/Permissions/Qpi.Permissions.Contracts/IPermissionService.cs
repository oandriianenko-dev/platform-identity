using Qpi.Permissions.Contracts.Models;

namespace Qpi.Permissions.Contracts;

/// <summary>Permission checks against current data, no caching (F-005).</summary>
public interface IPermissionService
{
    /// <summary>Whether the member's role in the tenant grants the tenant-wide permission.</summary>
    Task<bool> HasPermissionAsync(Guid tenantId, Guid userId, string permissionCode, CancellationToken ct);

    /// <summary>Whether the user is a configured <c>platform:admin</c> and the code is a platform-wide permission.</summary>
    Task<bool> HasPlatformPermissionAsync(Guid userId, string permissionCode, CancellationToken ct);

    /// <summary>The member's role and effective permissions: every tenant-wide code for <c>quorum:admin</c>.</summary>
    Task<MemberPermissions> GetMemberPermissionsAsync(Guid tenantId, Guid userId, CancellationToken ct);
}
