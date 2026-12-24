using Microsoft.EntityFrameworkCore;
using Qpi.Events.Contracts;
using Qpi.Permissions.DataAccess;
using Qpi.Tenants.Events.Contracts;

namespace Qpi.Permissions.Events;

/// <summary>Deletes the tenant's assignments, roles and (by cascade) role permissions.</summary>
internal sealed class TenantDeletedHandler(PermissionsDbContext db) : IEventHandler<TenantDeleted>, IDomainEventsHandler
{
    public async Task HandleAsync(TenantDeleted e, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.MemberRoles.Where(m => m.TenantId == e.TenantId).ExecuteDeleteAsync(ct);
        await db.Roles.Where(r => r.TenantId == e.TenantId).ExecuteDeleteAsync(ct);
        await tx.CommitAsync(ct);
    }
}
