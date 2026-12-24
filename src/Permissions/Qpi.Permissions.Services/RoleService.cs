using Microsoft.EntityFrameworkCore;
using Npgsql;
using Qpi.Permissions.Contracts;
using Qpi.Permissions.Contracts.Exceptions;
using Qpi.Permissions.Contracts.Models;
using Qpi.Permissions.DataAccess;
using Qpi.Permissions.DataAccess.Entities;
using Qpi.Permissions.Services.Rules;

namespace Qpi.Permissions.Services;

internal sealed class RoleService(PermissionsDbContext db, TimeProvider clock) : IRoleService
{
    public async Task<IReadOnlyList<RoleDto>> ListAsync(Guid tenantId, CancellationToken ct)
    {
        var roles = await db.Roles.AsNoTracking()
            .Where(r => r.TenantId == tenantId)
            .Include(r => r.Permissions)
            .OrderByDescending(r => r.IsSystem).ThenBy(r => r.Name)
            .ToListAsync(ct);

        var catalogue = roles.Any(r => r.IsSystem) ? await TenantCatalogueAsync(ct) : [];
        return roles.Select(r => ToDto(r, catalogue)).ToList();
    }

    public async Task<RoleDto> CreateAsync(Guid tenantId, RoleParameters parameters, CancellationToken ct)
    {
        var name = RoleRules.NormalizeCustomName(parameters.Name);
        var codes = await ValidateCodesAsync(parameters.Permissions, ct);
        await EnsureNameFreeAsync(tenantId, name, exceptRoleId: null, ct);

        var now = clock.GetUtcNow();
        var role = new Role
        {
            Id = Guid.CreateVersion7(),
            TenantId = tenantId,
            Name = name,
            CreatedAt = now,
            UpdatedAt = now,
            Permissions = codes.Select(c => new RolePermission { PermissionCode = c }).ToList(),
        };
        db.Roles.Add(role);
        await SaveAsync(name, ct);

        return ToDto(role, []);
    }

    public async Task<RoleDto> UpdateAsync(Guid tenantId, Guid roleId, RoleParameters parameters, CancellationToken ct)
    {
        var role = await FindAsync(tenantId, roleId, ct);
        if (role.IsSystem)
            throw SystemRole(role);

        var name = RoleRules.NormalizeCustomName(parameters.Name, role.Name);
        var codes = await ValidateCodesAsync(parameters.Permissions, ct);
        if (name != role.Name)
            await EnsureNameFreeAsync(tenantId, name, role.Id, ct);

        role.Name = name;
        role.Permissions.RemoveAll(p => !codes.Contains(p.PermissionCode));
        foreach (var code in codes.Where(c => role.Permissions.All(p => p.PermissionCode != c)))
            role.Permissions.Add(new RolePermission { RoleId = role.Id, PermissionCode = code });
        role.UpdatedAt = clock.GetUtcNow();
        await SaveAsync(name, ct);

        return ToDto(role, []);
    }

    public async Task DeleteAsync(Guid tenantId, Guid roleId, CancellationToken ct)
    {
        var role = await FindAsync(tenantId, roleId, ct);
        if (role.IsSystem)
            throw SystemRole(role);

        if (await db.MemberRoles.AnyAsync(m => m.RoleId == role.Id, ct))
            throw new RoleOperationException(RoleError.InUse, $"Role '{role.Name}' is still assigned to members.");

        db.Roles.Remove(role);
        await db.SaveChangesAsync(ct);
    }

    public async Task AssignAsync(Guid tenantId, Guid userId, Guid roleId, CancellationToken ct)
    {
        var role = await FindAsync(tenantId, roleId, ct);
        var current = await db.MemberRoles.Include(m => m.Role)
            .SingleOrDefaultAsync(m => m.TenantId == tenantId && m.UserId == userId, ct);

        if (current is null)
        {
            db.MemberRoles.Add(new MemberRole { TenantId = tenantId, UserId = userId, RoleId = role.Id });
        }
        else
        {
            if (current.RoleId == role.Id)
                return;

            // Every tenant keeps at least one quorum:admin (F-005 AC7).
            if (current.Role!.IsSystem
                && !await db.MemberRoles.AnyAsync(m => m.TenantId == tenantId && m.UserId != userId && m.Role!.IsSystem, ct))
                throw new RoleOperationException(RoleError.LastAdmin, $"This member is the tenant's last '{Role.AdminName}'.");

            current.RoleId = role.Id;  // one role per member: the new role replaces the old one
        }

        await db.SaveChangesAsync(ct);
    }

    private async Task<Role> FindAsync(Guid tenantId, Guid roleId, CancellationToken ct) =>
        await db.Roles.Include(r => r.Permissions).SingleOrDefaultAsync(r => r.Id == roleId && r.TenantId == tenantId, ct)
        ?? throw new RoleOperationException(RoleError.NotFound, "Role not found.");

    /// <summary>Distinct codes, each a known tenant-wide permission (F-005 AC11).</summary>
    private async Task<HashSet<string>> ValidateCodesAsync(IReadOnlyCollection<string> requested, CancellationToken ct)
    {
        var codes = requested.ToHashSet(StringComparer.Ordinal);
        var scopes = await db.Permissions.AsNoTracking()
            .Where(p => codes.Contains(p.Code))
            .ToDictionaryAsync(p => p.Code, p => p.Scope, StringComparer.Ordinal, ct);

        if (codes.FirstOrDefault(c => !scopes.ContainsKey(c)) is { } unknown)
            throw new RoleOperationException(RoleError.Invalid, $"Unknown permission '{unknown}'.");

        if (codes.FirstOrDefault(c => scopes[c] != PermissionScopes.Tenant) is { } platform)
            throw new RoleOperationException(RoleError.Invalid, $"Permission '{platform}' is platform-wide and can't be part of a tenant role.");

        return codes;
    }

    private async Task EnsureNameFreeAsync(Guid tenantId, string name, Guid? exceptRoleId, CancellationToken ct)
    {
        if (await db.Roles.AnyAsync(r => r.TenantId == tenantId && r.Name == name && r.Id != exceptRoleId, ct))
            throw NameTaken(name);
    }

    private async Task SaveAsync(string name, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw NameTaken(name);  // a concurrent request took the name after the check
        }
    }

    private async Task<List<string>> TenantCatalogueAsync(CancellationToken ct) =>
        await db.Permissions.Where(p => p.Scope == PermissionScopes.Tenant).Select(p => p.Code).ToListAsync(ct);

    private static RoleDto ToDto(Role role, IEnumerable<string> tenantCatalogue) =>
        new(role.Id, role.Name, role.IsSystem,
            RoleRules.EffectivePermissions(role.IsSystem, role.Permissions.Select(p => p.PermissionCode), tenantCatalogue));

    private static RoleOperationException SystemRole(Role role) =>
        new(RoleError.SystemRole, $"'{role.Name}' is a system role and can't be changed or deleted.");

    private static RoleOperationException NameTaken(string name) =>
        new(RoleError.NameTaken, $"A role named '{name}' already exists in this tenant.");
}
