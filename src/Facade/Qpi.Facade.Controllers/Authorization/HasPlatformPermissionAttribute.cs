using Microsoft.AspNetCore.Authorization;

namespace Qpi.Facade.Controllers.Authorization;

/// <summary>Requires a platform-wide permission, held only by <c>platform:admin</c> (F-005). Used on <c>/api/v1/platform/...</c>.</summary>
/// <param name="permissionCode">A platform-wide code from <c>PermissionCodes</c>.</param>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class HasPlatformPermissionAttribute(string permissionCode)
    : AuthorizeAttribute(PermissionPolicyProvider.PlatformPrefix + permissionCode)
{
    /// <summary>The required permission code.</summary>
    public string PermissionCode { get; } = permissionCode;
}
