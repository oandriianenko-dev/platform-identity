namespace Qpi.Facade.Contracts.Permissions;

/// <summary>A permission in the catalogue.</summary>
/// <param name="Code">The code checked by <c>[HasPermission]</c> or <c>[HasPlatformPermission]</c>.</param>
/// <param name="Scope">Tenant-wide or platform-wide.</param>
/// <param name="Description">What the permission allows, shown in the role editor.</param>
public sealed record PermissionDefinition(string Code, PermissionScope Scope, string Description);
