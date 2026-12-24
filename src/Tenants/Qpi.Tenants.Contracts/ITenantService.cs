using Qpi.Tenants.Contracts.Models;

namespace Qpi.Tenants.Contracts;

/// <summary>Creating, viewing, renaming and deleting tenants (F-004).</summary>
public interface ITenantService
{
    /// <summary>
    /// Creates the tenant and <paramref name="parameters"/>'s admin as its only member in one transaction,
    /// then publishes <c>TenantCreated</c>.
    /// Throws <see cref="InvalidTenantNameException"/> or <see cref="TenantSlugTakenException"/>.
    /// </summary>
    Task<TenantDto> CreateAsync(CreateTenantParameters parameters, CancellationToken ct);

    /// <summary>The tenant, or <c>null</c> if it doesn't exist.</summary>
    Task<TenantDto?> FindAsync(Guid tenantId, CancellationToken ct);

    /// <summary>The tenants the user is a member of, ordered by name. Empty if none.</summary>
    Task<IReadOnlyList<TenantDto>> ListForUserAsync(Guid userId, CancellationToken ct);

    /// <summary>
    /// Renames the tenant and regenerates its slug. <c>null</c> if the tenant doesn't exist.
    /// Throws <see cref="InvalidTenantNameException"/> or <see cref="TenantSlugTakenException"/>.
    /// </summary>
    Task<TenantDto?> RenameAsync(Guid tenantId, string name, CancellationToken ct);

    /// <summary>Deletes the tenant and its memberships, then publishes <c>TenantDeleted</c>. <c>false</c> if it doesn't exist.</summary>
    Task<bool> DeleteAsync(Guid tenantId, CancellationToken ct);
}
