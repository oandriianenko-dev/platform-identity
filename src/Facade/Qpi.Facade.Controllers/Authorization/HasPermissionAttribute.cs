using Microsoft.AspNetCore.Authorization;

namespace Qpi.Facade.Controllers.Authorization;

/// <summary>
/// Requires a tenant-wide permission in the tenant from the route's <c>{tenantId}</c>.
/// No valid token → 401; not a member → 404 (membership middleware, earlier); member without the permission → 403.
/// </summary>
/// <param name="permissionCode">A tenant-wide code from <c>PermissionCodes</c>.</param>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class HasPermissionAttribute(string permissionCode)
    : AuthorizeAttribute(PermissionPolicyProvider.TenantPrefix + permissionCode)
{
    /// <summary>The required permission code.</summary>
    public string PermissionCode { get; } = permissionCode;
}

/// <summary>Requires a platform-wide permission, held only by <c>platform:admin</c> (F-005). Used on <c>/api/v1/platform/...</c>.</summary>
/// <param name="permissionCode">A platform-wide code from <c>PermissionCodes</c>.</param>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class HasPlatformPermissionAttribute(string permissionCode)
    : AuthorizeAttribute(PermissionPolicyProvider.PlatformPrefix + permissionCode)
{
    /// <summary>The required permission code.</summary>
    public string PermissionCode { get; } = permissionCode;
}
