namespace Qpi.Facade.Contracts.Models;

/// <summary>Creates or replaces a role: the full name and the full set of permissions.</summary>
/// <param name="Name">2–64 characters, unique within the tenant. New names may not start with the reserved <c>quorum:</c> or <c>platform:</c> prefixes.</param>
/// <param name="Permissions">Tenant-wide permission codes from <c>GET /tenants/{tenantId}/permissions</c>. Platform codes are rejected.</param>
public sealed record RoleRequest(string Name, IReadOnlyList<string> Permissions);
