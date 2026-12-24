namespace Qpi.Tenants.Contracts.Models;

public sealed record TenantDto(Guid Id, string Name, string Slug, Guid CreatedBy, DateTimeOffset CreatedAt);
