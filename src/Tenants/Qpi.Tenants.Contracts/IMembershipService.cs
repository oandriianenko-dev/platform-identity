namespace Qpi.Tenants.Contracts;

/// <summary>Membership lookups (F-004), used by the tenant membership middleware (F-002) and by role assignment (F-005).</summary>
public interface IMembershipService
{
    Task<bool> IsMemberAsync(Guid tenantId, Guid userId, CancellationToken ct);
}
