namespace Qpi.Facade.Contracts.Models;

/// <summary>The current user's role and permissions in one tenant. Quorum services and the SPA use it to decide what the user may do.</summary>
/// <param name="Role">The member's role name, for example <c>quorum:admin</c>; <c>null</c> for a member with no role.</param>
/// <param name="Permissions">Every tenant-wide permission code the role grants. <c>quorum:admin</c> gets all of them.</param>
public sealed record MyPermissionsResponse(string? Role, IReadOnlyList<string> Permissions);
