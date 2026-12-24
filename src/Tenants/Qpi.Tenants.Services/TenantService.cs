using Microsoft.EntityFrameworkCore;
using Npgsql;
using Qpi.Events.Contracts;
using Qpi.Tenants.Contracts;
using Qpi.Tenants.Contracts.Exceptions;
using Qpi.Tenants.Contracts.Models;
using Qpi.Tenants.DataAccess;
using Qpi.Tenants.DataAccess.Entities;
using Qpi.Tenants.Events.Contracts;
using Qpi.Tenants.Services.Rules;

namespace Qpi.Tenants.Services;

internal sealed class TenantService(TenantsDbContext db, IEventPublisher events, TimeProvider clock) : ITenantService
{
    public async Task<TenantDto> CreateAsync(CreateTenantParameters parameters, CancellationToken ct)
    {
        var (name, slug) = TenantNameRules.Validate(parameters.Name);
        if (await db.Tenants.AnyAsync(t => t.Slug == slug, ct))
            throw new TenantSlugTakenException(name);

        var now = clock.GetUtcNow();
        var tenant = Tenant.Create(name, slug, parameters.CreatedBy, now);
        tenant.Memberships.Add(Membership.Create(tenant.Id, parameters.AdminUserId, now));
        db.Tenants.Add(tenant);

        // The tenant and its first membership in one transaction.
        await SaveAsync(name, ct);

        await events.PublishAsync(new TenantCreated(tenant.Id, parameters.AdminUserId, now), ct);   // after commit
        return ToDto(tenant);
    }

    public async Task<TenantDto?> FindAsync(Guid tenantId, CancellationToken ct) =>
        await db.Tenants.AsNoTracking()
            .Where(t => t.Id == tenantId)
            .Select(t => new TenantDto(t.Id, t.Name, t.Slug, t.CreatedBy, t.CreatedAt))
            .SingleOrDefaultAsync(ct);

    public async Task<IReadOnlyList<TenantDto>> ListForUserAsync(Guid userId, CancellationToken ct) =>
        await db.Tenants.AsNoTracking()
            .Where(t => t.Memberships.Any(m => m.UserId == userId))
            .OrderBy(t => t.Name)
            .Select(t => new TenantDto(t.Id, t.Name, t.Slug, t.CreatedBy, t.CreatedAt))
            .ToListAsync(ct);

    public async Task<TenantDto?> RenameAsync(Guid tenantId, string name, CancellationToken ct)
    {
        var (newName, slug) = TenantNameRules.Validate(name);

        var tenant = await db.Tenants.SingleOrDefaultAsync(t => t.Id == tenantId, ct);
        if (tenant is null)
            return null;

        // The tenant's own slug is fine: renaming "Acme" to "ACME" keeps the slug.
        if (await db.Tenants.AnyAsync(t => t.Slug == slug && t.Id != tenantId, ct))
            throw new TenantSlugTakenException(newName);

        tenant.Rename(newName, slug);
        await SaveAsync(newName, ct);
        return ToDto(tenant);
    }

    public async Task<bool> DeleteAsync(Guid tenantId, CancellationToken ct)
    {
        // One statement: the database cascades the delete to the memberships.
        var deleted = await db.Tenants.Where(t => t.Id == tenantId).ExecuteDeleteAsync(ct);
        if (deleted == 0)
            return false;

        await events.PublishAsync(new TenantDeleted(tenantId, clock.GetUtcNow()), ct);   // after commit
        return true;
    }

    /// <summary>Saves, turning a race on the unique slug index into <see cref="TenantSlugTakenException"/>.</summary>
    private async Task SaveAsync(string name, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new TenantSlugTakenException(name);
        }
    }

    private static TenantDto ToDto(Tenant t) => new(t.Id, t.Name, t.Slug, t.CreatedBy, t.CreatedAt);
}
