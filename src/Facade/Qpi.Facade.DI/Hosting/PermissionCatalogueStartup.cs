using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Qpi.Facade.Services.Startup;

namespace Qpi.Facade.DI.Hosting;

/// <summary>
/// Syncs the permission catalogue at startup (architecture Q20). Hosted services start in registration order,
/// and <c>AddFacade()</c> comes after the modules, so their migrations have run by now.
/// </summary>
internal sealed class PermissionCatalogueStartup(IServiceScopeFactory scopes) : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        await scope.ServiceProvider.GetRequiredService<PermissionCatalogueSync>().RunAsync(ct);
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
