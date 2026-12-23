namespace Qpi.Facade.Contracts;

public enum PermissionScope
{
    /// <summary>Combined into tenant roles. <c>quorum:admin</c> holds every one.</summary>
    Tenant,

    /// <summary>Held only by <c>platform:admin</c>.</summary>
    Platform,
}

public sealed record PermissionDefinition(string Code, PermissionScope Scope, string Description);

/// <summary>
/// Every permission code (F-004, F-005). The single source of truth: the facade passes <see cref="All"/>
/// to the Permissions module at startup (architecture Q20).
/// </summary>
public static class PermissionCodes
{
    // Tenant-wide
    public const string TenantMembersRead = "tenant.members.read";
    public const string TenantMembersManage = "tenant.members.manage";
    public const string TenantRolesRead = "tenant.roles.read";
    public const string TenantRolesCreate = "tenant.roles.create";
    public const string TenantRolesUpdate = "tenant.roles.update";
    public const string TenantRolesDelete = "tenant.roles.delete";

    // Platform-wide
    public const string PlatformTenantsCreate = "platform.tenants.create";
    public const string PlatformTenantsUpdate = "platform.tenants.update";
    public const string PlatformTenantsDelete = "platform.tenants.delete";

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
