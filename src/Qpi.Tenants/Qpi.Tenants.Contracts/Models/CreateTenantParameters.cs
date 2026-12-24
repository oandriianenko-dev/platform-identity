namespace Qpi.Tenants.Contracts.Models;

/// <param name="Name">The tenant name, checked against the F-004 name rules.</param>
/// <param name="AdminUserId">The tenant's only member, made <c>quorum:admin</c> by Permissions on <c>TenantCreated</c>.</param>
/// <param name="CreatedBy">The signed-up user, or the platform admin for a platform-created tenant.</param>
public sealed record CreateTenantParameters(string Name, Guid AdminUserId, Guid CreatedBy);
