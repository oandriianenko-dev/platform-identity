namespace Qpi.Facade.Contracts;

// API models for the tenant use cases (F-004).

/// <summary>A tenant: an item of <c>GET /me/tenants</c>, and the response of platform create and rename.</summary>
/// <param name="Id">The tenant's ID. API routes use it as <c>{tenantId}</c>.</param>
/// <param name="Name">The tenant's display name.</param>
/// <param name="Slug">The URL-friendly name the SPA shows in its URLs (<c>Tenant Brand One</c> → <c>tenant-brand-one</c>). Changes when the tenant is renamed.</param>
public sealed record TenantResponse(Guid Id, string Name, string Slug);

/// <summary>One tenant's details.</summary>
/// <param name="Id">The tenant's ID.</param>
/// <param name="Name">The tenant's display name.</param>
/// <param name="Slug">The URL-friendly name, unique across all tenants.</param>
/// <param name="CreatedAt">When the tenant was created (UTC).</param>
public sealed record TenantDetailsResponse(Guid Id, string Name, string Slug, DateTimeOffset CreatedAt);

/// <summary>Creates a tenant on behalf of an existing user (platform admins only).</summary>
/// <param name="Name">2–64 characters: Latin letters, digits, spaces, hyphens, underscores, dots, ampersands and apostrophes. Must produce a slug no other tenant has.</param>
/// <param name="AdminEmail">An existing user's email. That user becomes the tenant's only member and its <c>quorum:admin</c>.</param>
public sealed record CreateTenantRequest(string Name, string AdminEmail);

/// <summary>Renames a tenant (platform admins only). The slug changes too, so old SPA links stop working.</summary>
/// <param name="Name">2–64 characters: Latin letters, digits, spaces, hyphens, underscores, dots, ampersands and apostrophes. Must produce a slug no other tenant has.</param>
public sealed record RenameTenantRequest(string Name);

/// <summary>A member of a tenant.</summary>
/// <param name="UserId">The member's user ID.</param>
/// <param name="Email">The member's email; <c>null</c> only if Identity doesn't know the user.</param>
/// <param name="JoinedAt">When the user became a member (UTC).</param>
public sealed record MemberResponse(Guid UserId, string? Email, DateTimeOffset JoinedAt);
