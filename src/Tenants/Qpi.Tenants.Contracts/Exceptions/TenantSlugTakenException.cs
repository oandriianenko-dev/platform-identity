namespace Qpi.Tenants.Contracts.Exceptions;

/// <summary>Another tenant already has the slug the name produces (F-004: uniqueness is checked on the slug).</summary>
public sealed class TenantSlugTakenException(string name)
    : Exception($"Tenant name '{name}' is already taken.");
