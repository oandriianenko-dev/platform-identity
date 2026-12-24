using Microsoft.EntityFrameworkCore;
using Qpi.Events.Contracts;
using Qpi.Permissions.DataAccess;
using Qpi.Tenants.Events.Contracts;

namespace Qpi.Permissions.Events;

/// <summary>Deletes the removed member's role assignment.</summary>
internal sealed class MemberRemovedHandler(PermissionsDbContext db) : IEventHandler<MemberRemoved>, IDomainEventsHandler
{
    public Task HandleAsync(MemberRemoved e, CancellationToken ct) =>
        db.MemberRoles.Where(m => m.TenantId == e.TenantId && m.UserId == e.UserId).ExecuteDeleteAsync(ct);
}
