using Qpi.Facade.Contracts.Permissions;
using Qpi.Permissions.Contracts;
using Qpi.Permissions.Contracts.Models;

namespace Qpi.Facade.Services.Startup;

/// <summary>Passes <see cref="PermissionCodes.All"/> to the Permissions module, so it never defines codes itself (architecture Q20).</summary>
internal sealed class PermissionCatalogueSync(IPermissionCatalogueService catalogue)
{
    public Task RunAsync(CancellationToken ct) =>
        catalogue.SyncAsync(
            PermissionCodes.All.Select(p => new CatalogueEntry(p.Code, ToScope(p.Scope), p.Description)).ToList(),
            ct);

    private static CatalogueScope ToScope(PermissionScope scope) => scope switch
    {
        PermissionScope.Tenant => CatalogueScope.Tenant,
        PermissionScope.Platform => CatalogueScope.Platform,
        _ => throw new ArgumentOutOfRangeException(nameof(scope), scope, null),
    };
}
