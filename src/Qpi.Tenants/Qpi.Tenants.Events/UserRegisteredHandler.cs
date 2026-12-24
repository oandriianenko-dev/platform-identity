using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Qpi.Events.Contracts;
using Qpi.Identity.Events.Contracts;
using Qpi.Tenants.Contracts;
using Qpi.Tenants.Contracts.Exceptions;
using Qpi.Tenants.Contracts.Models;
using Qpi.Tenants.DataAccess;

namespace Qpi.Tenants.Events;

/// <summary>Creates the signed-up user's first tenant, with them as its only member (F-004).</summary>
internal sealed class UserRegisteredHandler(TenantsDbContext db, ITenantService tenants, ILogger<UserRegisteredHandler> logger)
    : IEventHandler<UserRegistered>, IDomainEventsHandler
{
    public async Task HandleAsync(UserRegistered @event, CancellationToken ct)
    {
        if (await db.Tenants.AnyAsync(t => t.CreatedBy == @event.UserId, ct))
            return;   // repeated event

        try
        {
            // One transaction for the tenant and the membership; TenantCreated is published after commit.
            await tenants.CreateAsync(new CreateTenantParameters(@event.TenantName, @event.UserId, @event.UserId), ct);
        }
        catch (Exception ex) when (ex is TenantSlugTakenException or InvalidTenantNameException)
        {
            // Sign-up checked the name, so this is the accepted race (F-004 Non-functional): the user is left
            // with no tenant. Retrying can't help, so it's logged instead of rethrown.
            logger.LogWarning(ex, "No tenant created for user {UserId}: tenant name '{TenantName}' was rejected",
                @event.UserId, @event.TenantName);
        }
    }
}
