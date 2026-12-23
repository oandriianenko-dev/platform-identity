using Qpi.Facade.Contracts;
using Qpi.Tenants.Contracts;

namespace Qpi.Facade.Services;

internal sealed class TenantFacade(IMembershipService memberships) : ITenantFacade
{
    public Task<bool> IsMemberAsync(Guid userId, Guid tenantId, CancellationToken ct) =>
        memberships.IsMemberAsync(tenantId, userId, ct);
}
