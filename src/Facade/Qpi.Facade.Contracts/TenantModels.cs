namespace Qpi.Facade.Contracts;

// API models for the tenant use cases (F-004).

/// <summary><c>GET /me/tenants</c> items, and the response of platform create and rename.</summary>
public sealed record TenantResponse(Guid Id, string Name, string Slug);

/// <summary><c>GET /tenants/{tenantId}</c>.</summary>
public sealed record TenantDetailsResponse(Guid Id, string Name, string Slug, DateTimeOffset CreatedAt);

/// <summary><c>POST /platform/tenants</c>: <paramref name="AdminEmail"/> names an existing user, who becomes the only member.</summary>
public sealed record CreateTenantRequest(string Name, string AdminEmail);

/// <summary><c>PUT /platform/tenants/{id}</c>.</summary>
public sealed record RenameTenantRequest(string Name);

/// <summary><c>GET /tenants/{tenantId}/members</c> items. <paramref name="Email"/> is <c>null</c> only if Identity doesn't know the user.</summary>
public sealed record MemberResponse(Guid UserId, string? Email, DateTimeOffset JoinedAt);
