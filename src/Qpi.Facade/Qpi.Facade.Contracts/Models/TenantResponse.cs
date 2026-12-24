namespace Qpi.Facade.Contracts.Models;

/// <summary>A tenant: an item of <c>GET /me/tenants</c>, and the response of platform create and rename.</summary>
/// <param name="Id">The tenant's ID. API routes use it as <c>{tenantId}</c>.</param>
/// <param name="Name">The tenant's display name.</param>
/// <param name="Slug">The URL-friendly name the SPA shows in its URLs (<c>Tenant Brand One</c> → <c>tenant-brand-one</c>). Changes when the tenant is renamed.</param>
public sealed record TenantResponse(Guid Id, string Name, string Slug);
