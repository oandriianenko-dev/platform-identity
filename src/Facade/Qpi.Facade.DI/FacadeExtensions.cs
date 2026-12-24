using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Qpi.Facade.Contracts;
using Qpi.Facade.Controllers.Authorization;
using Qpi.Facade.DI.Hosting;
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
        services.AddHostedService<PermissionCatalogueStartup>();  // after the modules' migrators (F-005, Q20)

        services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
        services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
        services.AddScoped<IAuthorizationHandler, PlatformPermissionAuthorizationHandler>();

        return services;
    }
}
