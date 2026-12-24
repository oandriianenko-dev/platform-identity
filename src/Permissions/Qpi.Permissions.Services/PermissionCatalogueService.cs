using Microsoft.EntityFrameworkCore;
using Qpi.Permissions.Contracts;
using Qpi.Permissions.Contracts.Models;
using Qpi.Permissions.DataAccess;
using Qpi.Permissions.DataAccess.Entities;

namespace Qpi.Permissions.Services;

internal sealed class PermissionCatalogueService(PermissionsDbContext db) : IPermissionCatalogueService
{
    public async Task SyncAsync(IReadOnlyCollection<CatalogueEntry> entries, CancellationToken ct)
    {
        var known = await db.Permissions.ToDictionaryAsync(p => p.Code, StringComparer.Ordinal, ct);

        foreach (var entry in entries)
        {
            var scope = ToScope(entry.Scope);
            if (known.TryGetValue(entry.Code, out var existing))
            {
                existing.Scope = scope;
                existing.Description = entry.Description;
            }
            else
            {
                db.Permissions.Add(new Permission { Code = entry.Code, Scope = scope, Description = entry.Description });
            }
        }

        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<CatalogueEntry>> GetTenantPermissionsAsync(CancellationToken ct) =>
        await db.Permissions.AsNoTracking()
            .Where(p => p.Scope == PermissionScopes.Tenant)
            .OrderBy(p => p.Code)
            .Select(p => new CatalogueEntry(p.Code, CatalogueScope.Tenant, p.Description))
            .ToListAsync(ct);

    private static string ToScope(CatalogueScope scope) => scope switch
    {
        CatalogueScope.Tenant => PermissionScopes.Tenant,
        CatalogueScope.Platform => PermissionScopes.Platform,
        _ => throw new ArgumentOutOfRangeException(nameof(scope), scope, null),
    };
}
