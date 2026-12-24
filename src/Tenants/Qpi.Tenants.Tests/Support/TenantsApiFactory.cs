using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Qpi.Events.Contracts;
using Qpi.Facade.Contracts;
using Qpi.Identity.Contracts;
using Qpi.Identity.Events.Contracts;
using Qpi.Permissions.Contracts;
using Qpi.Tenants.DataAccess;
using Qpi.Tenants.DataAccess.Entities;
using Qpi.Tenants.Events.Contracts;
using Qpi.Tenants.Tests.Fakes;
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
