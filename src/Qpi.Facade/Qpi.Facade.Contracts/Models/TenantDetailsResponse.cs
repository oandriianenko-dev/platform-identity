namespace Qpi.Facade.Contracts.Models;

/// <summary>One tenant's details.</summary>
/// <param name="Id">The tenant's ID.</param>
/// <param name="Name">The tenant's display name.</param>
/// <param name="Slug">The URL-friendly name, unique across all tenants.</param>
/// <param name="CreatedAt">When the tenant was created (UTC).</param>
public sealed record TenantDetailsResponse(Guid Id, string Name, string Slug, DateTimeOffset CreatedAt);
