namespace Qpi.Facade.Contracts;

/// <summary>Tenant use cases (F-004). Also used by the tenant membership middleware (F-002).</summary>
public interface ITenantFacade
{
    /// <summary>Whether the user is a member of the tenant. A tenant that doesn't exist counts as "not a member".</summary>
    Task<bool> IsMemberAsync(Guid userId, Guid tenantId, CancellationToken ct);
}
