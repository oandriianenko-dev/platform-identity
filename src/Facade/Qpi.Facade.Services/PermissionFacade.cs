using Qpi.Facade.Contracts;
using Qpi.Permissions.Contracts;
using Qpi.Tenants.Contracts;

namespace Qpi.Facade.Services;

internal sealed class PermissionFacade(
    IPermissionService permissions,
    IPermissionCatalogueService catalogue,
    IRoleService roles,
    IMembershipService memberships) : IPermissionFacade
{
    public Task<bool> HasPermissionAsync(Guid userId, Guid tenantId, string permissionCode, CancellationToken ct) =>
        permissions.HasPermissionAsync(tenantId, userId, permissionCode, ct);

    public Task<bool> HasPlatformPermissionAsync(Guid userId, string permissionCode, CancellationToken ct) =>
        permissions.HasPlatformPermissionAsync(userId, permissionCode, ct);

    public async Task<MyPermissionsResponse> GetMyPermissionsAsync(Guid userId, Guid tenantId, CancellationToken ct)
    {
        var result = await permissions.GetMemberPermissionsAsync(tenantId, userId, ct);
        return new MyPermissionsResponse(result.Role, result.Permissions);
    }

    public async Task<IReadOnlyList<PermissionResponse>> GetPermissionCatalogueAsync(CancellationToken ct) =>
        (await catalogue.GetTenantPermissionsAsync(ct)).Select(p => new PermissionResponse(p.Code, p.Description)).ToList();

    public async Task<IReadOnlyList<RoleResponse>> GetRolesAsync(Guid tenantId, CancellationToken ct) =>
        (await roles.ListAsync(tenantId, ct)).Select(ToResponse).ToList();

    public Task<RoleResponse> CreateRoleAsync(Guid tenantId, RoleRequest request, CancellationToken ct) =>
        Translate(async () => ToResponse(await roles.CreateAsync(tenantId, ToParameters(request), ct)));

    public Task<RoleResponse> UpdateRoleAsync(Guid tenantId, Guid roleId, RoleRequest request, CancellationToken ct) =>
        Translate(async () => ToResponse(await roles.UpdateAsync(tenantId, roleId, ToParameters(request), ct)));

    public Task DeleteRoleAsync(Guid tenantId, Guid roleId, CancellationToken ct) =>
        Translate(async () =>
        {
            await roles.DeleteAsync(tenantId, roleId, ct);
            return true;
        });

    public async Task AssignRoleAsync(Guid tenantId, Guid userId, AssignRoleRequest request, CancellationToken ct)
    {
        // Two modules, two steps: membership lives in Tenants, the assignment in Permissions.
        if (!await memberships.IsMemberAsync(tenantId, userId, ct))
            throw new RoleAssigneeNotFoundException("The user isn't a member of this tenant.");

        await Translate(async () =>
        {
            await roles.AssignAsync(tenantId, userId, request.RoleId, ct);
            return true;
        });
    }

    /// <summary>Maps the module's refusal to the facade exception the controller turns into a status code.</summary>
    private static async Task<T> Translate<T>(Func<Task<T>> action)
    {
        try
        {
            return await action();
        }
        catch (RoleOperationException ex)
        {
            throw ex.Error switch
            {
                RoleError.NotFound => new RoleNotFoundException(ex.Message),
                RoleError.Invalid => new InvalidRoleException(ex.Message),
                RoleError.NameTaken or RoleError.SystemRole or RoleError.InUse or RoleError.LastAdmin => new RoleConflictException(ex.Message),
                _ => ex,
            };
        }
    }

    private static RoleParameters ToParameters(RoleRequest request) => new(request.Name, request.Permissions ?? []);

    private static RoleResponse ToResponse(RoleDto role) => new(role.Id, role.Name, role.IsSystem, role.Permissions);
}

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
