using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Qpi.Permissions.DataAccess;

namespace Qpi.Permissions.DI.Hosting;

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
