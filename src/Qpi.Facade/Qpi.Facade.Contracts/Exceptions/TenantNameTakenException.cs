namespace Qpi.Facade.Contracts.Exceptions;

/// <summary>Another tenant already has the slug this name produces (F-004) → 409.</summary>
public sealed class TenantNameTakenException(string tenantName)
    : Exception($"Tenant name '{tenantName}' is already taken.");
