using Microsoft.EntityFrameworkCore;
using Qpi.Events.Contracts;
using Qpi.Permissions.DataAccess;
using Qpi.Permissions.DataAccess.Entities;
using Qpi.Permissions.Events.Defaults;
using Qpi.Tenants.Events.Contracts;

namespace Qpi.Permissions.Events;

/// <summary>Creates the tenant's permission matrix and makes <c>AdminUserId</c> its <c>quorum:admin</c>.</summary>
internal sealed class TenantCreatedHandler(PermissionsDbContext db, TimeProvider clock)
    : IEventHandler<TenantCreated>, IDomainEventsHandler
{
    public async Task HandleAsync(TenantCreated e, CancellationToken ct)
    {
        if (await db.Roles.AnyAsync(r => r.TenantId == e.TenantId, ct))
            return;  // repeated event

        var catalogue = (await db.Permissions
                .Where(p => p.Scope == PermissionScopes.Tenant)
                .Select(p => p.Code)
                .ToListAsync(ct))
            .ToHashSet(StringComparer.Ordinal);
        var now = clock.GetUtcNow();

        var admin = NewRole(e.TenantId, Role.AdminName, isSystem: true, [], now);
        db.Roles.Add(admin);
        foreach (var (name, codes) in DefaultRoles.Editable)
            db.Roles.Add(NewRole(e.TenantId, name, isSystem: false, codes.Where(catalogue.Contains), now));

        db.MemberRoles.Add(new MemberRole { TenantId = e.TenantId, UserId = e.AdminUserId, RoleId = admin.Id });
        await db.SaveChangesAsync(ct);
    }

    private static Role NewRole(Guid tenantId, string name, bool isSystem, IEnumerable<string> codes, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(),
        TenantId = tenantId,
        Name = name,
        IsSystem = isSystem,
        CreatedAt = now,
        UpdatedAt = now,
        Permissions = codes.Select(c => new RolePermission { PermissionCode = c }).ToList(),
    };
}
