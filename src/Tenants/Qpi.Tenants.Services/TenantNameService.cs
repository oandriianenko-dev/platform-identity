using Microsoft.EntityFrameworkCore;
using Qpi.Tenants.Contracts;
using Qpi.Tenants.DataAccess;
using Qpi.Tenants.Services.Rules;

namespace Qpi.Tenants.Services;

internal sealed class TenantNameService(TenantsDbContext db) : ITenantNameService
{
    public async Task<bool> IsNameAvailableAsync(string name, CancellationToken ct)
    {
        var (_, slug) = TenantNameRules.Validate(name);
        return !await db.Tenants.AnyAsync(t => t.Slug == slug, ct);
    }
}
