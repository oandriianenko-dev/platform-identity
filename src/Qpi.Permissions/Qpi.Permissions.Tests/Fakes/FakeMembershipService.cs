using System.Collections.Concurrent;
using Qpi.Tenants.Contracts;

namespace Qpi.Permissions.Tests.Fakes;

public sealed class FakeMembershipService : IMembershipService
{
    private readonly ConcurrentDictionary<(Guid TenantId, Guid UserId), bool> _members = new();

    public void Add(Guid tenantId, Guid userId) => _members[(tenantId, userId)] = true;

    public void Remove(Guid tenantId, Guid userId) => _members.TryRemove((tenantId, userId), out _);

    public Task<bool> IsMemberAsync(Guid tenantId, Guid userId, CancellationToken ct) =>
        Task.FromResult(_members.ContainsKey((tenantId, userId)));
}
