namespace Qpi.Facade.Contracts;

/// <summary>Where a permission applies.</summary>
public enum PermissionScope
{
    /// <summary>Combined into tenant roles. <c>quorum:admin</c> holds every one.</summary>
    Tenant,

    /// <summary>Held only by <c>platform:admin</c>.</summary>
    Platform,
}

/// <summary>A permission in the catalogue.</summary>
/// <param name="Code">The code checked by <c>[HasPermission]</c> or <c>[HasPlatformPermission]</c>.</param>
/// <param name="Scope">Tenant-wide or platform-wide.</param>
/// <param name="Description">What the permission allows, shown in the role editor.</param>
public sealed record PermissionDefinition(string Code, PermissionScope Scope, string Description);

/// <summary>
/// Every permission code (F-004, F-005). The single source of truth: the facade passes <see cref="All"/>
/// to the Permissions module at startup (architecture Q20).
/// </summary>
public static class PermissionCodes
{
    // Tenant-wide
    /// <summary>View the tenant's members.</summary>
    public const string TenantMembersRead = "tenant.members.read";
    /// <summary>Remove members and assign their roles.</summary>
    public const string TenantMembersManage = "tenant.members.manage";
    /// <summary>View roles and the permission catalogue.</summary>
    public const string TenantRolesRead = "tenant.roles.read";
    /// <summary>Create roles.</summary>
    public const string TenantRolesCreate = "tenant.roles.create";
    /// <summary>Rename roles and change their permissions.</summary>
    public const string TenantRolesUpdate = "tenant.roles.update";
    /// <summary>Delete roles.</summary>
    public const string TenantRolesDelete = "tenant.roles.delete";

    // Platform-wide
    /// <summary>Create tenants (platform admins only).</summary>
    public const string PlatformTenantsCreate = "platform.tenants.create";
    /// <summary>Rename tenants (platform admins only).</summary>
    public const string PlatformTenantsUpdate = "platform.tenants.update";
    /// <summary>Delete tenants (platform admins only).</summary>
    public const string PlatformTenantsDelete = "platform.tenants.delete";

    /// <summary>The whole catalogue, with scopes and descriptions.</summary>
    public static IReadOnlyList<PermissionDefinition> All { get; } =
    [
        new(TenantMembersRead, PermissionScope.Tenant, "View the tenant's members"),
        new(TenantMembersManage, PermissionScope.Tenant, "Remove members and assign their roles"),
        new(TenantRolesRead, PermissionScope.Tenant, "View roles and the permission catalogue"),
        new(TenantRolesCreate, PermissionScope.Tenant, "Create roles"),
        new(TenantRolesUpdate, PermissionScope.Tenant, "Rename roles and change their permissions"),
        new(TenantRolesDelete, PermissionScope.Tenant, "Delete roles"),
        new(PlatformTenantsCreate, PermissionScope.Platform, "Create tenants"),
        new(PlatformTenantsUpdate, PermissionScope.Platform, "Rename tenants"),
        new(PlatformTenantsDelete, PermissionScope.Platform, "Delete tenants"),
    ];
}
