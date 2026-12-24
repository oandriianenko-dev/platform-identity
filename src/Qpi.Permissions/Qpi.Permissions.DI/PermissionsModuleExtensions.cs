using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Qpi.Events;
using Qpi.Permissions.Contracts;
using Qpi.Permissions.DataAccess;
using Qpi.Permissions.Services;
using Qpi.Permissions.Services.Settings;

namespace Qpi.Permissions.DI;

public static class PermissionsModuleExtensions
{
    public static IServiceCollection AddPermissionsModule(this IServiceCollection services, IConfiguration configuration)
    {
        // Configuration is read when services are resolved, so test hosts can override it.
        services.AddDbContext<PermissionsDbContext>((sp, o) => PermissionsDbContext.Configure(o, sp.GetRequiredService<IConfiguration>().GetConnectionString("Qpi")
            ?? throw new InvalidOperationException("Connection string 'Qpi' is missing.")));

        services.AddDomainEventHandlers(typeof(Qpi.Permissions.Events.AssemblyMarker).Assembly);

        // Feature services are registered below (F-005).
        services.AddOptions<PlatformAdminsOptions>().BindConfiguration(PlatformAdminsOptions.Section);
        services.AddScoped<IPermissionCatalogueService, PermissionCatalogueService>();
        services.AddScoped<IPermissionService, PermissionService>();
        services.AddScoped<IRoleService, RoleService>();
        services.AddScoped<IAdminGuardService, AdminGuardService>();

        return services;
    }

    /// <summary>
    /// Applies the Permissions module's pending migrations to its <c>permissions</c> schema. Run by <c>Qpi.MigrationsRunner</c>,
    /// never at app startup.
    /// </summary>
    public static async Task MigratePermissionsDatabaseAsync(this IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<PermissionsDbContext>().Database.MigrateAsync(ct);
    }
}
