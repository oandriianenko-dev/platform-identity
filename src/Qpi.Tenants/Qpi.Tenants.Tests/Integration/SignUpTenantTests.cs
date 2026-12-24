using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Qpi.Identity.Events.Contracts;
using Qpi.Tenants.Contracts;
using Qpi.Tenants.Contracts.Exceptions;
using Qpi.Tenants.DataAccess;
using Qpi.Tenants.Events.Contracts;
using Qpi.Tenants.Tests.Support;
using Qpi.Tests.Common;

namespace Qpi.Tenants.Tests.Integration;

/// <summary>F-004 AC1–3 and AC6 (sign-up side): the first tenant from <c>UserRegistered</c>, and the name check sign-up uses.</summary>
public sealed class SignUpTenantTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task UserRegistered_creates_the_tenant_with_the_user_as_only_member_and_publishes_TenantCreated()
    {
        await using var api = new TenantsApiFactory(postgres);

        var (userId, tenantId) = await api.SignUpAsync("Tenant Brand One");

        var (tenant, members) = await api.WithScopeAsync(async sp =>
        {
            var db = sp.GetRequiredService<TenantsDbContext>();
            return (await db.Tenants.SingleAsync(Ct), await db.Memberships.ToListAsync(Ct));
        });
        tenant.Id.ShouldBe(tenantId);
        tenant.Name.ShouldBe("Tenant Brand One");
        tenant.Slug.ShouldBe("tenant-brand-one");
        tenant.CreatedBy.ShouldBe(userId);
        tenant.CreatedAt.ShouldBe(api.Clock.GetUtcNow());
        members.ShouldHaveSingleItem().UserId.ShouldBe(userId);

        var created = api.Events.Of<TenantCreated>().ShouldHaveSingleItem();
        created.ShouldBe(new TenantCreated(tenantId, userId, api.Clock.GetUtcNow()));
    }

    [Fact]
    public async Task UserRegistered_handled_twice_creates_one_tenant_and_one_TenantCreated()
    {
        await using var api = new TenantsApiFactory(postgres);
        var userId = api.AddUser();
        var @event = new UserRegistered(userId, api.Users.EmailOf(userId), "Acme", api.Clock.GetUtcNow());

        await api.PublishAndWaitAsync(@event);
        await api.PublishAndWaitAsync(@event);

        (await CountTenantsAsync(api)).ShouldBe(1);
        api.Events.Of<TenantCreated>().ShouldHaveSingleItem();
    }

    [Fact]
    public async Task UserRegistered_with_a_name_taken_since_the_sign_up_check_leaves_the_user_without_a_tenant()
    {
        await using var api = new TenantsApiFactory(postgres);
        await api.SignUpAsync("Acme");
        var userId = api.AddUser();

        await api.PublishAndWaitAsync(new UserRegistered(userId, api.Users.EmailOf(userId), "ACME", api.Clock.GetUtcNow()));

        (await CountTenantsAsync(api)).ShouldBe(1);
        api.Events.Of<TenantCreated>().ShouldNotContain(e => e.AdminUserId == userId);
    }

    [Theory]
    [InlineData("ACME")]
    [InlineData("Acme")]
    [InlineData("acme.")]
    [InlineData(" -acme- ")]
    public async Task Name_is_unavailable_when_another_tenant_has_its_slug(string name)
    {
        await using var api = new TenantsApiFactory(postgres);
        await api.SignUpAsync("acme");

        var available = await api.WithScopeAsync(sp => sp.GetRequiredService<ITenantNameService>().IsNameAvailableAsync(name, Ct));

        available.ShouldBeFalse();
    }

    [Fact]
    public async Task Name_is_available_when_no_tenant_has_its_slug()
    {
        await using var api = new TenantsApiFactory(postgres);
        await api.SignUpAsync("Acme");

        var available = await api.WithScopeAsync(sp => sp.GetRequiredService<ITenantNameService>().IsNameAvailableAsync("Acme Two", Ct));

        available.ShouldBeTrue();
    }

    [Theory]
    [InlineData("Моя компанія")]
    [InlineData("&&")]
    [InlineData("A")]
    public async Task Name_check_rejects_an_invalid_name(string name)
    {
        await using var api = new TenantsApiFactory(postgres);

        await Should.ThrowAsync<InvalidTenantNameException>(() =>
            api.WithScopeAsync(sp => sp.GetRequiredService<ITenantNameService>().IsNameAvailableAsync(name, Ct)));
    }

    private static Task<int> CountTenantsAsync(TenantsApiFactory api) =>
        api.WithScopeAsync(sp => sp.GetRequiredService<TenantsDbContext>().Tenants.CountAsync(Ct));
}
