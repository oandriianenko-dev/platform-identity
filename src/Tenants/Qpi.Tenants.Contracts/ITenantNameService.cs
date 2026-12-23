namespace Qpi.Tenants.Contracts;

/// <summary>Tenant name rules (F-004), used by sign-up (F-001) before the user is created.</summary>
public interface ITenantNameService
{
    /// <summary>
    /// Whether no tenant has the slug this name produces.
    /// Throws <see cref="InvalidTenantNameException"/> if the name breaks the name or slug rules.
    /// </summary>
    Task<bool> IsNameAvailableAsync(string name, CancellationToken ct);
}

/// <summary>The tenant name breaks the F-004 name or slug rules (length, allowed characters, slug too short).</summary>
public sealed class InvalidTenantNameException(string message) : Exception(message);
