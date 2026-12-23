using Microsoft.EntityFrameworkCore;
using Qpi.Events.Contracts;
using Qpi.Permissions.DataAccess;
using Qpi.Tenants.Events.Contracts;

namespace Qpi.Permissions.Events;

/// <summary>
/// The default roles copied into every new tenant (F-005). <c>quorum:admin</c> has no rows: it holds every tenant-wide code.
/// Codes not (yet) in the catalogue are skipped; the <c>quorum.*</c> codes join these lists when they are specified.
/// </summary>
internal static class DefaultRoles
{
    public static readonly IReadOnlyList<(string Name, string[] Permissions)> Editable =
    [
        ("quorum:editor", ["tenant.members.read"]),
        ("quorum:viewer", ["tenant.members.read"]),
    ];
}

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

/// <summary>Deletes the removed member's role assignment.</summary>
internal sealed class MemberRemovedHandler(PermissionsDbContext db) : IEventHandler<MemberRemoved>, IDomainEventsHandler
{
    public Task HandleAsync(MemberRemoved e, CancellationToken ct) =>
        db.MemberRoles.Where(m => m.TenantId == e.TenantId && m.UserId == e.UserId).ExecuteDeleteAsync(ct);
}
