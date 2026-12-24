using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Qpi.Events;
using Qpi.Tenants.Contracts;
using Qpi.Tenants.DataAccess;
using Qpi.Tenants.DI.Hosting;
using Qpi.Tenants.Services;

namespace Qpi.Tenants.DI;

public static class TenantsModuleExtensions
{
    public static IServiceCollection AddTenantsModule(this IServiceCollection services, IConfiguration configuration)
    {
        // Configuration is read when services are resolved, so test hosts can override it.
        services.AddDbContext<TenantsDbContext>((sp, o) => TenantsDbContext.Configure(o, sp.GetRequiredService<IConfiguration>().GetConnectionString("Qpi")
            ?? throw new InvalidOperationException("Connection string 'Qpi' is missing.")));
        services.AddHostedService<TenantsMigrator>();

        services.AddDomainEventHandlers(typeof(Qpi.Tenants.Events.AssemblyMarker).Assembly);

        // Feature services are registered below (F-004).
        services.AddScoped<ITenantNameService, TenantNameService>();
        services.AddScoped<IMembershipService, MembershipService>();
        services.AddScoped<ITenantService, TenantService>();
        services.AddScoped<ITenantMembersService, TenantMembersService>();

        return services;
    }
}
