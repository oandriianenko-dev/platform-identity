using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Qpi.Permissions.Contracts;
using Qpi.Permissions.DataAccess;

namespace Qpi.Permissions.Services;

/// <summary>The users who hold <c>platform:admin</c>, from configuration <c>PlatformAdmins:UserIds</c> (F-005).</summary>
internal sealed class PlatformAdminsOptions
{
    public const string Section = "PlatformAdmins";

    public List<Guid> UserIds { get; set; } = [];
}

internal sealed class PermissionService(PermissionsDbContext db, IOptions<PlatformAdminsOptions> platformAdmins) : IPermissionService
{
    public async Task<bool> HasPermissionAsync(Guid tenantId, Guid userId, string permissionCode, CancellationToken ct) =>
        (await GetMemberPermissionsAsync(tenantId, userId, ct)).Permissions.Contains(permissionCode, StringComparer.Ordinal);

    public async Task<bool> HasPlatformPermissionAsync(Guid userId, string permissionCode, CancellationToken ct) =>
        platformAdmins.Value.UserIds.Contains(userId)
        && await db.Permissions.AnyAsync(p => p.Code == permissionCode && p.Scope == PermissionScopes.Platform, ct);

    public async Task<MemberPermissions> GetMemberPermissionsAsync(Guid tenantId, Guid userId, CancellationToken ct)
    {
        var role = await db.MemberRoles.AsNoTracking()
            .Where(m => m.TenantId == tenantId && m.UserId == userId)
            .Select(m => new { m.Role!.Name, m.Role.IsSystem, Codes = m.Role.Permissions.Select(p => p.PermissionCode).ToList() })
            .FirstOrDefaultAsync(ct);

        if (role is null)
            return new MemberPermissions(null, []);

        // Only the system role needs the catalogue: it holds every tenant-wide code.
        var catalogue = role.IsSystem
            ? await db.Permissions.Where(p => p.Scope == PermissionScopes.Tenant).Select(p => p.Code).ToListAsync(ct)
            : [];

        return new MemberPermissions(role.Name, RoleRules.EffectivePermissions(role.IsSystem, role.Codes, catalogue));
    }
}
