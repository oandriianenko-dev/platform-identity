namespace Qpi.Facade.Contracts;

/// <summary>Permission checks and the permission matrix (F-005). Used by <c>[HasPermission]</c> and <c>[HasPlatformPermission]</c>.</summary>
public interface IPermissionFacade
{
    /// <summary>Whether the member's role in the tenant grants the tenant-wide permission. Checked against current data, no caching.</summary>
    Task<bool> HasPermissionAsync(Guid userId, Guid tenantId, string permissionCode, CancellationToken ct);

    /// <summary>Whether the user is a configured <c>platform:admin</c> and so holds the platform-wide permission.</summary>
    Task<bool> HasPlatformPermissionAsync(Guid userId, string permissionCode, CancellationToken ct);
}
