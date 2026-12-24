using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Qpi.Facade.Contracts;
using Qpi.Facade.Controllers.Authorization;
using Qpi.Facade.Services;
using Qpi.Facade.Services.Startup;

namespace Qpi.Facade.DI;

public static class FacadeExtensions
{
    /// <summary>Registers the facade services and the permission authorization (policy provider, handlers).</summary>
    public static IServiceCollection AddFacade(this IServiceCollection services)
    {
        services.AddScoped<ITenantFacade, TenantFacade>();
        services.AddScoped<IPermissionFacade, PermissionFacade>();
        services.AddScoped<IAccountFacade, AccountFacade>();
        services.AddScoped<IAuthFacade, AuthFacade>();
        services.AddScoped<PermissionCatalogueSync>();

        services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
        services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
        services.AddScoped<IAuthorizationHandler, PlatformPermissionAuthorizationHandler>();

        return services;
    }

    /// <summary>
    /// Seeds the permission catalogue from <see cref="Qpi.Facade.Contracts.Permissions.PermissionCodes.All"/> (architecture Q20):
    /// inserts new codes and updates known ones. Run by <c>Qpi.MigrationsRunner</c> after the migrations.
    /// </summary>
    public static async Task SeedPermissionCatalogueAsync(this IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<PermissionCatalogueSync>().RunAsync(ct);
    }
}
