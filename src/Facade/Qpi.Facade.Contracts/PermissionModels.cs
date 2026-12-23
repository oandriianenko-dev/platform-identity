namespace Qpi.Facade.Contracts;

// API models for F-005.

/// <summary>The current user's role and permissions in one tenant. Quorum services and the SPA use it to decide what the user may do.</summary>
/// <param name="Role">The member's role name, for example <c>quorum:admin</c>; <c>null</c> for a member with no role.</param>
/// <param name="Permissions">Every tenant-wide permission code the role grants. <c>quorum:admin</c> gets all of them.</param>
public sealed record MyPermissionsResponse(string? Role, IReadOnlyList<string> Permissions);

/// <summary>A tenant-wide permission that roles can contain.</summary>
/// <param name="Code">The permission code, for example <c>tenant.members.manage</c>.</param>
/// <param name="Description">What the permission allows, for the role editor.</param>
public sealed record PermissionResponse(string Code, string Description);

/// <summary>A role in the tenant's permission matrix.</summary>
/// <param name="Id">The role's ID.</param>
/// <param name="Name">Unique within the tenant. Default roles use the <c>quorum:</c> prefix.</param>
/// <param name="IsSystem"><c>true</c> only for <c>quorum:admin</c>, which can't be edited or deleted and always has every tenant-wide permission.</param>
/// <param name="Permissions">The tenant-wide permission codes the role grants.</param>
public sealed record RoleResponse(Guid Id, string Name, bool IsSystem, IReadOnlyList<string> Permissions);

/// <summary>Creates or replaces a role: the full name and the full set of permissions.</summary>
/// <param name="Name">2–64 characters, unique within the tenant. New names may not start with the reserved <c>quorum:</c> or <c>platform:</c> prefixes.</param>
/// <param name="Permissions">Tenant-wide permission codes from <c>GET /tenants/{tenantId}/permissions</c>. Platform codes are rejected.</param>
public sealed record RoleRequest(string Name, IReadOnlyList<string> Permissions);

/// <summary>Gives a member a role. A member has one role; this replaces the previous one.</summary>
/// <param name="RoleId">A role of the same tenant.</param>
public sealed record AssignRoleRequest(Guid RoleId);

/// <summary>The role doesn't exist in the route's tenant (404).</summary>
/// <param name="message">What wasn't found.</param>
public sealed class RoleNotFoundException(string message) : Exception(message);

/// <summary>The target user isn't a member of the tenant (404).</summary>
/// <param name="message">What wasn't found.</param>
public sealed class RoleAssigneeNotFoundException(string message) : Exception(message);

/// <summary>Bad role name or permission codes (400).</summary>
/// <param name="message">Which rule the request breaks.</param>
public sealed class InvalidRoleException(string message) : Exception(message);

/// <summary>System role, name taken, role in use, or last <c>quorum:admin</c> (409).</summary>
/// <param name="message">Why the change conflicts.</param>
public sealed class RoleConflictException(string message) : Exception(message);
