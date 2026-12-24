using Microsoft.EntityFrameworkCore;
using Qpi.Events.Contracts;
using Qpi.Tenants.Contracts;
using Qpi.Tenants.Contracts.Models;
using Qpi.Tenants.DataAccess;
using Qpi.Tenants.Events.Contracts;

namespace Qpi.Tenants.Services;

internal sealed class TenantMembersService(TenantsDbContext db, IEventPublisher events, TimeProvider clock) : ITenantMembersService
{
    public async Task<IReadOnlyList<MemberDto>> ListAsync(Guid tenantId, CancellationToken ct) =>
        await db.Memberships.AsNoTracking()
            .Where(m => m.TenantId == tenantId)
            .OrderBy(m => m.JoinedAt).ThenBy(m => m.UserId)
            .Select(m => new MemberDto(m.UserId, m.JoinedAt))
            .ToListAsync(ct);

    public async Task<bool> RemoveAsync(Guid tenantId, Guid userId, CancellationToken ct)
    {
        var removed = await db.Memberships
            .Where(m => m.TenantId == tenantId && m.UserId == userId)
            .ExecuteDeleteAsync(ct);
        if (removed == 0)
            return false;

        await events.PublishAsync(new MemberRemoved(tenantId, userId, clock.GetUtcNow()), ct);   // after commit
        return true;
    }
}
