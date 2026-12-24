using System.Collections.Concurrent;
using Qpi.Permissions.Contracts;

namespace Qpi.Tenants.Tests.Fakes;

/// <summary>Stands in for F-005's "last <c>quorum:admin</c>" rule.</summary>
public sealed class FakeAdminGuard : IAdminGuardService
{
    private readonly ConcurrentDictionary<(Guid TenantId, Guid UserId), bool> _lastAdmins = new();

    public void MarkLastAdmin(Guid tenantId, Guid userId) => _lastAdmins[(tenantId, userId)] = true;

    public Task<bool> IsLastAdminAsync(Guid tenantId, Guid userId, CancellationToken ct) =>
        Task.FromResult(_lastAdmins.ContainsKey((tenantId, userId)));
}
