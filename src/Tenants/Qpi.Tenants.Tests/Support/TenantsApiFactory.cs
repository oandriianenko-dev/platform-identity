using System.Collections.Concurrent;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Qpi.Events.Contracts;
using Qpi.Facade.Contracts;
using Qpi.Facade.Contracts.Models;
using Qpi.Facade.Contracts.Permissions;
using Qpi.Identity.Contracts;
using Qpi.Identity.Events.Contracts;
using Qpi.Permissions.Contracts;
using Qpi.Tenants.DataAccess;
using Qpi.Tenants.DataAccess.Entities;
using Qpi.Tenants.Events.Contracts;
using Qpi.Tests.Common;

namespace Qpi.Tenants.Tests.Support;

/// <summary>
/// The real API with fakes for what other modules provide (Identity's user directory, Permissions' checks
/// and admin guard), and a recorder for the events Tenants publishes.
/// </summary>
public sealed class TenantsApiFactory(PostgresFixture postgres) : QpiApiFactory(postgres)
{
    public FakePermissionFacade Permissions { get; } = new();

    public FakeUserDirectory Users { get; } = new();

    public FakeAdminGuard AdminGuard { get; } = new();

    public RecordedEvents Events { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IPermissionFacade>();
            services.AddSingleton<IPermissionFacade>(Permissions);
            services.RemoveAll<IUserDirectory>();
            services.AddSingleton<IUserDirectory>(Users);
            services.RemoveAll<IAdminGuardService>();
            services.AddSingleton<IAdminGuardService>(AdminGuard);

            services.AddSingleton<IEventHandler<TenantCreated>>(Events);
            services.AddSingleton<IEventHandler<TenantDeleted>>(Events);
            services.AddSingleton<IEventHandler<MemberRemoved>>(Events);
        });
    }

    /// <summary>Signs a new user up (as Identity would) and waits until their tenant is created. Returns the user and tenant IDs.</summary>
    public async Task<(Guid UserId, Guid TenantId)> SignUpAsync(string tenantName, string? email = null)
    {
        var userId = Guid.CreateVersion7();
        Users.Add(userId, email ?? $"{userId:N}@example.com");
        await PublishAndWaitAsync(new UserRegistered(userId, Users.EmailOf(userId), tenantName, Clock.GetUtcNow()));
        var created = Events.Of<TenantCreated>().Single(e => e.AdminUserId == userId);
        return (userId, created.TenantId);
    }

    /// <summary>Adds a new user as a member (invitations are F-006).</summary>
    public async Task<Guid> AddMemberAsync(Guid tenantId, string? email = null)
    {
        var userId = AddUser(email);
        await AddMembershipAsync(tenantId, userId);
        return userId;
    }

    /// <summary>Adds an existing user to a tenant directly in the database.</summary>
    public Task AddMembershipAsync(Guid tenantId, Guid userId) =>
        WithScopeAsync(async sp =>
        {
            var db = sp.GetRequiredService<TenantsDbContext>();
            db.Memberships.Add(Membership.Create(tenantId, userId, Clock.GetUtcNow()));
            await db.SaveChangesAsync();
        });

    /// <summary>A registered user with no tenant.</summary>
    public Guid AddUser(string? email = null)
    {
        var userId = Guid.CreateVersion7();
        Users.Add(userId, email ?? $"{userId:N}@example.com");
        return userId;
    }
}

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

/// <summary>Stands in for Identity's user lookups (F-001).</summary>
public sealed class FakeUserDirectory : IUserDirectory
{
    private readonly ConcurrentDictionary<Guid, string> _emails = new();

    public void Add(Guid userId, string email) => _emails[userId] = email;

    public string EmailOf(Guid userId) => _emails[userId];

    public Task<Guid?> FindUserIdByEmailAsync(string email, CancellationToken ct) =>
        Task.FromResult(_emails.Where(e => string.Equals(e.Value, email, StringComparison.OrdinalIgnoreCase))
            .Select(e => (Guid?)e.Key).FirstOrDefault());

    public Task<IReadOnlyDictionary<Guid, string>> GetEmailsAsync(IReadOnlyCollection<Guid> userIds, CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<Guid, string>>(
            userIds.Where(_emails.ContainsKey).ToDictionary(id => id, id => _emails[id]));
}

/// <summary>Stands in for F-005's "last <c>quorum:admin</c>" rule.</summary>
public sealed class FakeAdminGuard : IAdminGuardService
{
    private readonly ConcurrentDictionary<(Guid TenantId, Guid UserId), bool> _lastAdmins = new();

    public void MarkLastAdmin(Guid tenantId, Guid userId) => _lastAdmins[(tenantId, userId)] = true;

    public Task<bool> IsLastAdminAsync(Guid tenantId, Guid userId, CancellationToken ct) =>
        Task.FromResult(_lastAdmins.ContainsKey((tenantId, userId)));
}

/// <summary>Records the events Tenants publishes.</summary>
public sealed class RecordedEvents : IEventHandler<TenantCreated>, IEventHandler<TenantDeleted>, IEventHandler<MemberRemoved>
{
    private readonly ConcurrentQueue<IEvent> _events = new();

    public IReadOnlyList<T> Of<T>() where T : IEvent => [.. _events.OfType<T>()];

    public Task HandleAsync(TenantCreated @event, CancellationToken ct) => Record(@event);

    public Task HandleAsync(TenantDeleted @event, CancellationToken ct) => Record(@event);

    public Task HandleAsync(MemberRemoved @event, CancellationToken ct) => Record(@event);

    private Task Record(IEvent @event)
    {
        _events.Enqueue(@event);
        return Task.CompletedTask;
    }
}
