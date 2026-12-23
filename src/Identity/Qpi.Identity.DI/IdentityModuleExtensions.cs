using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Qpi.Identity.DataAccess;

namespace Qpi.Identity.DI;

public static class IdentityModuleExtensions
{
    public static IServiceCollection AddIdentityModule(this IServiceCollection services, IConfiguration configuration)
    {
        // Configuration is read when services are resolved, so test hosts can override it.
        services.AddDbContext<IdentityModuleDbContext>((sp, o) => IdentityModuleDbContext.Configure(o, sp.GetRequiredService<IConfiguration>().GetConnectionString("Qpi")
            ?? throw new InvalidOperationException("Connection string 'Qpi' is missing.")));
        services.AddHostedService<IdentityMigrator>();

        // Feature services are registered below (F-001, F-002, F-003).

        return services;
    }
}

/// <summary>Applies the module's migrations at startup when <c>Database:MigrateOnStartup</c> is true.</summary>
internal sealed class IdentityMigrator(IServiceScopeFactory scopes, IConfiguration configuration) : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        if (!configuration.GetValue<bool>("Database:MigrateOnStartup"))
            return;

        using var scope = scopes.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IdentityModuleDbContext>().Database.MigrateAsync(ct);
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
