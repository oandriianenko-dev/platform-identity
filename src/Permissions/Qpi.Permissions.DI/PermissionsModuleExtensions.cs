using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Qpi.Events;
using Qpi.Permissions.Contracts;
using Qpi.Permissions.DataAccess;
using Qpi.Permissions.Services;

namespace Qpi.Permissions.DI;

public static class PermissionsModuleExtensions
{
    public static IServiceCollection AddPermissionsModule(this IServiceCollection services, IConfiguration configuration)
    {
        // Configuration is read when services are resolved, so test hosts can override it.
        services.AddDbContext<PermissionsDbContext>((sp, o) => PermissionsDbContext.Configure(o, sp.GetRequiredService<IConfiguration>().GetConnectionString("Qpi")
            ?? throw new InvalidOperationException("Connection string 'Qpi' is missing.")));
        services.AddHostedService<PermissionsMigrator>();

        services.AddDomainEventHandlers(typeof(Qpi.Permissions.Events.AssemblyMarker).Assembly);

        // Feature services are registered below (F-005).
        services.AddOptions<PlatformAdminsOptions>().BindConfiguration(PlatformAdminsOptions.Section);
        services.AddScoped<IPermissionCatalogueService, PermissionCatalogueService>();
        services.AddScoped<IPermissionService, PermissionService>();
        services.AddScoped<IRoleService, RoleService>();
        services.AddScoped<IAdminGuardService, AdminGuardService>();

        return services;
    }
}

/// <summary>Applies the module's migrations at startup when <c>Database:MigrateOnStartup</c> is true.</summary>
internal sealed class PermissionsMigrator(IServiceScopeFactory scopes, IConfiguration configuration) : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        if (!configuration.GetValue<bool>("Database:MigrateOnStartup"))
            return;

        using var scope = scopes.CreateScope();
        await scope.ServiceProvider.GetRequiredService<PermissionsDbContext>().Database.MigrateAsync(ct);
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
