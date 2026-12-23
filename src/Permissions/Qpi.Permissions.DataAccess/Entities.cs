namespace Qpi.Permissions.DataAccess;

/// <summary>A code in the permission catalogue (F-005). Codes come from the facade at startup (architecture Q20).</summary>
public sealed class Permission
{
    public required string Code { get; init; }

    /// <summary><see cref="PermissionScopes.Tenant"/> or <see cref="PermissionScopes.Platform"/>.</summary>
    public required string Scope { get; set; }

    public required string Description { get; set; }
}

public static class PermissionScopes
{
    public const string Tenant = "tenant";
    public const string Platform = "platform";
}

/// <summary>A role in one tenant. <see cref="IsSystem"/> is true only for <c>quorum:admin</c> (F-005).</summary>
public sealed class Role
{
    /// <summary>The system role: not editable, implicitly holds every tenant-wide permission.</summary>
    public const string AdminName = "quorum:admin";

    public Guid Id { get; init; }
    public Guid TenantId { get; init; }
    public required string Name { get; set; }
    public bool IsSystem { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; set; }

    public List<RolePermission> Permissions { get; init; } = [];
}

/// <summary>One cell of the matrix. <c>quorum:admin</c> has no rows here.</summary>
public sealed class RolePermission
{
    public Guid RoleId { get; init; }
    public required string PermissionCode { get; init; }
}

/// <summary>A member's role in a tenant. One role per member: the key is (<see cref="TenantId"/>, <see cref="UserId"/>).</summary>
public sealed class MemberRole
{
    public Guid TenantId { get; init; }
    public Guid UserId { get; init; }
    public Guid RoleId { get; set; }

    public Role? Role { get; init; }
}
