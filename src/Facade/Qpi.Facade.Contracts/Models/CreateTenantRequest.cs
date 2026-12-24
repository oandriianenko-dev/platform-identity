namespace Qpi.Facade.Contracts.Models;

/// <summary>Creates a tenant on behalf of an existing user (platform admins only).</summary>
/// <param name="Name">2–64 characters: Latin letters, digits, spaces, hyphens, underscores, dots, ampersands and apostrophes. Must produce a slug no other tenant has.</param>
/// <param name="AdminEmail">An existing user's email. That user becomes the tenant's only member and its <c>quorum:admin</c>.</param>
public sealed record CreateTenantRequest(string Name, string AdminEmail);
