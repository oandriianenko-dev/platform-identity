using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Qpi.Events;
using Qpi.Tenants.Contracts;
using Qpi.Tenants.DataAccess;
using Qpi.Tenants.Services;

namespace Qpi.Tenants.DI;

public static class TenantsModuleExtensions
{
    public static IServiceCollection AddTenantsModule(this IServiceCollection services, IConfiguration configuration)
    {
        // Configuration is read when services are resolved, so test hosts can override it.
        services.AddDbContext<TenantsDbContext>((sp, o) => TenantsDbContext.Configure(o, sp.GetRequiredService<IConfiguration>().GetConnectionString("Qpi")
            ?? throw new InvalidOperationException("Connection string 'Qpi' is missing.")));

        services.AddDomainEventHandlers(typeof(Qpi.Tenants.Events.AssemblyMarker).Assembly);

        // Feature services are registered below (F-004).
        services.AddScoped<ITenantNameService, TenantNameService>();
        services.AddScoped<IMembershipService, MembershipService>();
        services.AddScoped<ITenantService, TenantService>();
        services.AddScoped<ITenantMembersService, TenantMembersService>();

        return services;
    }

    /// <summary>
    /// Applies the Tenants module's pending migrations to its <c>tenants</c> schema. Run by <c>Qpi.MigrationsRunner</c>,
    /// never at app startup.
    /// </summary>
    public static async Task MigrateTenantsDatabaseAsync(this IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<TenantsDbContext>().Database.MigrateAsync(ct);
    }
}
