using System.Collections.Concurrent;
using Qpi.Facade.Contracts;
using Qpi.Facade.Contracts.Models;
using Qpi.Facade.Contracts.Permissions;

namespace Qpi.Tenants.Tests.Fakes;

/// <summary>Stands in for F-005's permission checks: grant tenant permissions and the platform admin role per test.</summary>
public sealed class FakePermissionFacade : IPermissionFacade
{
    private readonly ConcurrentDictionary<(Guid UserId, Guid TenantId, string Code), bool> _granted = new();
    private readonly ConcurrentDictionary<Guid, bool> _platformAdmins = new();

    public void Grant(Guid userId, Guid tenantId, params string[] codes)
    {
        foreach (var code in codes)
            _granted[(userId, tenantId, code)] = true;
    }

    /// <summary>Every tenant-wide permission, like <c>quorum:admin</c>.</summary>
    public void GrantTenantAdmin(Guid userId, Guid tenantId) =>
        Grant(userId, tenantId, [.. PermissionCodes.All.Where(p => p.Scope == PermissionScope.Tenant).Select(p => p.Code)]);

    public void MakePlatformAdmin(Guid userId) => _platformAdmins[userId] = true;

    public Task<bool> HasPermissionAsync(Guid userId, Guid tenantId, string permissionCode, CancellationToken ct) =>
        Task.FromResult(_granted.ContainsKey((userId, tenantId, permissionCode)));

    public Task<bool> HasPlatformPermissionAsync(Guid userId, string permissionCode, CancellationToken ct) =>
        Task.FromResult(_platformAdmins.ContainsKey(userId)
            && PermissionCodes.All.Any(p => p.Code == permissionCode && p.Scope == PermissionScope.Platform));

    // Role management (F-005) isn't exercised by tenant tests.
    public Task<MyPermissionsResponse> GetMyPermissionsAsync(Guid userId, Guid tenantId, CancellationToken ct) => throw new NotSupportedException();
    public Task<IReadOnlyList<PermissionResponse>> GetPermissionCatalogueAsync(CancellationToken ct) => throw new NotSupportedException();
    public Task<IReadOnlyList<RoleResponse>> GetRolesAsync(Guid tenantId, CancellationToken ct) => throw new NotSupportedException();
    public Task<RoleResponse> CreateRoleAsync(Guid tenantId, RoleRequest request, CancellationToken ct) => throw new NotSupportedException();
    public Task<RoleResponse> UpdateRoleAsync(Guid tenantId, Guid roleId, RoleRequest request, CancellationToken ct) => throw new NotSupportedException();
    public Task DeleteRoleAsync(Guid tenantId, Guid roleId, CancellationToken ct) => throw new NotSupportedException();
    public Task AssignRoleAsync(Guid tenantId, Guid userId, AssignRoleRequest request, CancellationToken ct) => throw new NotSupportedException();
}
