namespace Qpi.Facade.Contracts.Exceptions;

/// <summary>The tenant doesn't exist → 404.</summary>
public sealed class TenantNotFoundException(Guid tenantId) : Exception($"Tenant '{tenantId}' was not found.");
