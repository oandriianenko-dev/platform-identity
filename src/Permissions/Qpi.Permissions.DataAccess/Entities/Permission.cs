namespace Qpi.Permissions.DataAccess.Entities;

/// <summary>A code in the permission catalogue (F-005). Codes come from the facade at startup (architecture Q20).</summary>
public sealed class Permission
{
    public required string Code { get; init; }

    /// <summary><see cref="PermissionScopes.Tenant"/> or <see cref="PermissionScopes.Platform"/>.</summary>
    public required string Scope { get; set; }

    public required string Description { get; set; }
}
