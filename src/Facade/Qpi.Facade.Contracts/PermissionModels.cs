namespace Qpi.Facade.Contracts;

// API models for F-005.

/// <summary><c>GET /tenants/{tenantId}/me/permissions</c>. <see cref="Role"/> is <c>null</c> for a member with no role.</summary>
public sealed record MyPermissionsResponse(string? Role, IReadOnlyList<string> Permissions);

public sealed record PermissionResponse(string Code, string Description);

public sealed record RoleResponse(Guid Id, string Name, bool IsSystem, IReadOnlyList<string> Permissions);

/// <summary>Body of creating and updating a role: the full name and the full set of tenant-wide codes.</summary>
public sealed record RoleRequest(string Name, IReadOnlyList<string> Permissions);

public sealed record AssignRoleRequest(Guid RoleId);

/// <summary>The role doesn't exist in the route's tenant (404).</summary>
public sealed class RoleNotFoundException(string message) : Exception(message);

/// <summary>The target user isn't a member of the tenant (404).</summary>
public sealed class RoleAssigneeNotFoundException(string message) : Exception(message);

/// <summary>Bad role name or permission codes (400).</summary>
public sealed class InvalidRoleException(string message) : Exception(message);

/// <summary>System role, name taken, role in use, or last <c>quorum:admin</c> (409).</summary>
public sealed class RoleConflictException(string message) : Exception(message);
