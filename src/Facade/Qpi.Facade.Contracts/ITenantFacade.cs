using Qpi.Facade.Contracts.Exceptions;
using Qpi.Facade.Contracts.Models;

namespace Qpi.Facade.Contracts;

/// <summary>Tenant use cases (F-004). Also used by the tenant membership middleware (F-002).</summary>
public interface ITenantFacade
{
    /// <summary>Whether the user is a member of the tenant. A tenant that doesn't exist counts as "not a member".</summary>
    Task<bool> IsMemberAsync(Guid userId, Guid tenantId, CancellationToken ct);

    /// <summary>The user's tenants. Empty if they have none.</summary>
    Task<IReadOnlyList<TenantResponse>> GetMyTenantsAsync(Guid userId, CancellationToken ct);

    /// <summary>Throws <see cref="TenantNotFoundException"/>.</summary>
    Task<TenantDetailsResponse> GetTenantAsync(Guid tenantId, CancellationToken ct);

    /// <summary>
    /// Platform create: the user with <c>adminEmail</c> becomes the only member, <paramref name="platformAdminId"/> is recorded as creator.
    /// Throws <see cref="TenantValidationException"/> (invalid name, unknown email) or <see cref="TenantNameTakenException"/>.
    /// </summary>
    Task<TenantResponse> CreateTenantAsync(Guid platformAdminId, CreateTenantRequest request, CancellationToken ct);

    /// <summary>Throws <see cref="TenantValidationException"/>, <see cref="TenantNotFoundException"/> or <see cref="TenantNameTakenException"/>.</summary>
    Task<TenantResponse> RenameTenantAsync(Guid tenantId, RenameTenantRequest request, CancellationToken ct);

    /// <summary>Throws <see cref="TenantNotFoundException"/>.</summary>
    Task DeleteTenantAsync(Guid tenantId, CancellationToken ct);

    /// <summary>The tenant's members with their emails.</summary>
    Task<IReadOnlyList<MemberResponse>> GetMembersAsync(Guid tenantId, CancellationToken ct);

    /// <summary>
    /// Removes <paramref name="userId"/> from the tenant on behalf of <paramref name="actingUserId"/>.
    /// Throws <see cref="CannotRemoveSelfException"/>, <see cref="LastTenantAdminException"/> or <see cref="MemberNotFoundException"/>.
    /// </summary>
    Task RemoveMemberAsync(Guid actingUserId, Guid tenantId, Guid userId, CancellationToken ct);
}
