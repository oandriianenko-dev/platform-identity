using Microsoft.EntityFrameworkCore;
using Qpi.Tenants.Contracts;
using Qpi.Tenants.DataAccess;

namespace Qpi.Tenants.Services;

internal sealed class MembershipService(TenantsDbContext db) : IMembershipService
{
    // A membership can't exist without its tenant (FK), so a missing tenant is "not a member".
    public Task<bool> IsMemberAsync(Guid tenantId, Guid userId, CancellationToken ct) =>
        db.Memberships.AnyAsync(m => m.TenantId == tenantId && m.UserId == userId, ct);
}
