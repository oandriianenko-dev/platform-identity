using System.Collections.Concurrent;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Qpi.Tenants.Contracts;
using Qpi.Tenants.Events.Contracts;
using Qpi.Tests.Common;

namespace Qpi.Permissions.Tests;

/// <summary>
/// The real API with memberships faked: membership is owned by the Tenants module (F-004),
/// and the membership middleware and role assignment both ask <see cref="IMembershipService"/>.
/// </summary>
public sealed class PermissionsApiFactory(PostgresFixture postgres, IReadOnlyDictionary<string, string?>? settings = null)
    : QpiApiFactory(postgres, settings)
{
    public FakeMembershipService Memberships { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IMembershipService>();
            services.AddSingleton<IMembershipService>(Memberships);
        });
    }

    /// <summary>A tenant whose only member is its admin, set up the way Tenants would: membership, then <see cref="TenantCreated"/>.</summary>
    public async Task<Guid> CreateTenantAsync(Guid adminUserId)
    {
        var tenantId = Guid.CreateVersion7();
        Memberships.Add(tenantId, adminUserId);
        await PublishAndWaitAsync(new TenantCreated(tenantId, adminUserId, Clock.GetUtcNow()));
        return tenantId;
    }

    /// <summary>A new member with no role yet.</summary>
    public Guid AddMember(Guid tenantId)
    {
        var userId = Guid.CreateVersion7();
        Memberships.Add(tenantId, userId);
        return userId;
    }
}

public sealed class FakeMembershipService : IMembershipService
{
    private readonly ConcurrentDictionary<(Guid TenantId, Guid UserId), bool> _members = new();

    public void Add(Guid tenantId, Guid userId) => _members[(tenantId, userId)] = true;

    public void Remove(Guid tenantId, Guid userId) => _members.TryRemove((tenantId, userId), out _);

    public Task<bool> IsMemberAsync(Guid tenantId, Guid userId, CancellationToken ct) =>
        Task.FromResult(_members.ContainsKey((tenantId, userId)));
}
