using Microsoft.EntityFrameworkCore;
using Qpi.Permissions.Contracts;
using Qpi.Permissions.DataAccess;

namespace Qpi.Permissions.Services;

internal sealed class AdminGuardService(PermissionsDbContext db) : IAdminGuardService
{
    public async Task<bool> IsLastAdminAsync(Guid tenantId, Guid userId, CancellationToken ct)
    {
        var admins = await db.MemberRoles.AsNoTracking()
            .Where(m => m.TenantId == tenantId && m.Role!.IsSystem)
            .Select(m => m.UserId)
            .OrderBy(id => id)
            .Take(2)
            .ToListAsync(ct);

        return admins is [var only] && only == userId;
    }
}
