using Qpi.Facade.Contracts;

namespace Qpi.Facade.Services;

internal sealed class PermissionFacade : IPermissionFacade
{
    // F-005 implements both checks on top of the Permissions module.
    public Task<bool> HasPermissionAsync(Guid userId, Guid tenantId, string permissionCode, CancellationToken ct) =>
        throw new NotImplementedException("F-005");

    public Task<bool> HasPlatformPermissionAsync(Guid userId, string permissionCode, CancellationToken ct) =>
        throw new NotImplementedException("F-005");
}
