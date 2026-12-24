using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Qpi.Facade.Contracts.Models;
using Qpi.Tenants.DataAccess;
using Qpi.Tenants.Events.Contracts;
using Qpi.Tenants.Tests.Support;
using Qpi.Tests.Common;

namespace Qpi.Tenants.Tests.Integration;

/// <summary>F-004 AC4, AC5, AC6, AC8, AC9: <c>/api/v1/platform/tenants</c>.</summary>
public sealed class PlatformTenantsTests(PostgresFixture postgres)
{
    private const string Path = "/api/v1/platform/tenants";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Platform_admin_creates_a_tenant_whose_only_member_is_the_named_user()
    {
        await using var api = new TenantsApiFactory(postgres);
        var platformAdmin = PlatformAdmin(api);
        var adminUserId = api.AddUser("Owner@Example.com");

        var response = await api.CreateClientFor(platformAdmin)
            .PostAsJsonAsync(Path, new CreateTenantRequest("Tenant Brand One", "owner@example.com"), Ct);
        await api.WhenEventsHandledAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var body = (await response.Content.ReadFromJsonAsync<TenantResponse>(Ct))!;
        body.Name.ShouldBe("Tenant Brand One");
        body.Slug.ShouldBe("tenant-brand-one");
        response.Headers.Location!.ToString().ShouldBe($"/api/v1/tenants/{body.Id}");

        var (tenant, members) = await api.WithScopeAsync(async sp =>
        {
            var db = sp.GetRequiredService<TenantsDbContext>();
            return (await db.Tenants.SingleAsync(t => t.Id == body.Id, Ct), await db.Memberships.Where(m => m.TenantId == body.Id).ToListAsync(Ct));
        });
        tenant.CreatedBy.ShouldBe(platformAdmin);
        members.ShouldHaveSingleItem().UserId.ShouldBe(adminUserId);
        api.Events.Of<TenantCreated>().ShouldHaveSingleItem().ShouldBe(new TenantCreated(body.Id, adminUserId, api.Clock.GetUtcNow()));
    }

    [Fact]
    public async Task Create_with_an_unknown_admin_email_is_400()
    {
        await using var api = new TenantsApiFactory(postgres);

        var response = await api.CreateClientFor(PlatformAdmin(api))
            .PostAsJsonAsync(Path, new CreateTenantRequest("Acme", "nobody@example.com"), Ct);

        response.ShouldBeProblem(HttpStatusCode.BadRequest);
        await AssertNoTenantAsync(api, "acme");
    }

    [Fact]
    public async Task Create_with_a_taken_name_is_409()
    {
        await using var api = new TenantsApiFactory(postgres);
        await api.SignUpAsync("Acme");
        var owner = api.AddUser();

        var response = await api.CreateClientFor(PlatformAdmin(api))
            .PostAsJsonAsync(Path, new CreateTenantRequest("ACME", api.Users.EmailOf(owner)), Ct);

        response.ShouldBeProblem(HttpStatusCode.Conflict);
        (await response.Content.ReadAsStringAsync(Ct)).ShouldContain("already taken");
    }

    [Theory]
    [InlineData("Моя компанія")]
    [InlineData("&&")]
    [InlineData("A")]
    public async Task Create_with_an_invalid_name_is_400(string name)
    {
        await using var api = new TenantsApiFactory(postgres);
        var owner = api.AddUser();

        var response = await api.CreateClientFor(PlatformAdmin(api))
            .PostAsJsonAsync(Path, new CreateTenantRequest(name, api.Users.EmailOf(owner)), Ct);

        response.ShouldBeProblem(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Tenant_quorum_admin_who_is_not_a_platform_admin_gets_403_on_every_platform_endpoint()
    {
        await using var api = new TenantsApiFactory(postgres);
        var (userId, tenantId) = await api.SignUpAsync("Acme");
        api.Permissions.GrantTenantAdmin(userId, tenantId);
        var client = api.CreateClientFor(userId);

        var create = await client.PostAsJsonAsync(Path, new CreateTenantRequest("Other", api.Users.EmailOf(userId)), Ct);
        var rename = await client.PutAsJsonAsync($"{Path}/{tenantId}", new RenameTenantRequest("Renamed"), Ct);
        var delete = await client.DeleteAsync($"{Path}/{tenantId}", Ct);

        create.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        rename.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        delete.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Platform_endpoints_without_a_token_are_401()
    {
        await using var api = new TenantsApiFactory(postgres);

        var response = await api.CreateAnonymousClient().DeleteAsync($"{Path}/{Guid.CreateVersion7()}", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Rename_changes_the_name_and_the_slug()
    {
        await using var api = new TenantsApiFactory(postgres);
        var (userId, tenantId) = await api.SignUpAsync("Acme");

        var response = await api.CreateClientFor(PlatformAdmin(api))
            .PutAsJsonAsync($"{Path}/{tenantId}", new RenameTenantRequest("  Acme & Co. "), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<TenantResponse>(Ct)).ShouldBe(new TenantResponse(tenantId, "Acme & Co.", "acme-co"));
        var mine = await api.CreateClientFor(userId).GetFromJsonAsync<List<TenantResponse>>("/api/v1/me/tenants", Ct);
        mine.ShouldBe([new TenantResponse(tenantId, "Acme & Co.", "acme-co")]);
    }

    [Fact]
    public async Task Rename_to_a_name_with_the_same_slug_keeps_the_tenant_its_slug()
    {
        await using var api = new TenantsApiFactory(postgres);
        var (_, tenantId) = await api.SignUpAsync("Acme");

        var response = await api.CreateClientFor(PlatformAdmin(api))
            .PutAsJsonAsync($"{Path}/{tenantId}", new RenameTenantRequest("ACME"), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<TenantResponse>(Ct)).ShouldBe(new TenantResponse(tenantId, "ACME", "acme"));
    }

    [Fact]
    public async Task Rename_to_a_taken_name_is_409()
    {
        await using var api = new TenantsApiFactory(postgres);
        await api.SignUpAsync("Acme");
        var (_, tenantId) = await api.SignUpAsync("Globex");

        var response = await api.CreateClientFor(PlatformAdmin(api))
            .PutAsJsonAsync($"{Path}/{tenantId}", new RenameTenantRequest("acme"), Ct);

        response.ShouldBeProblem(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Rename_to_an_invalid_name_is_400()
    {
        await using var api = new TenantsApiFactory(postgres);
        var (_, tenantId) = await api.SignUpAsync("Acme");

        var response = await api.CreateClientFor(PlatformAdmin(api))
            .PutAsJsonAsync($"{Path}/{tenantId}", new RenameTenantRequest("Моя компанія"), Ct);

        response.ShouldBeProblem(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Rename_of_an_unknown_tenant_is_404()
    {
        await using var api = new TenantsApiFactory(postgres);

        var response = await api.CreateClientFor(PlatformAdmin(api))
            .PutAsJsonAsync($"{Path}/{Guid.CreateVersion7()}", new RenameTenantRequest("Acme"), Ct);

        response.ShouldBeProblem(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Delete_removes_the_tenant_and_its_memberships_publishes_TenantDeleted_and_later_calls_are_404()
    {
        await using var api = new TenantsApiFactory(postgres);
        var (userId, tenantId) = await api.SignUpAsync("Acme");
        await api.AddMemberAsync(tenantId);
        var (_, otherTenantId) = await api.SignUpAsync("Globex");

        var response = await api.CreateClientFor(PlatformAdmin(api)).DeleteAsync($"{Path}/{tenantId}", Ct);
        await api.WhenEventsHandledAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var (tenantIds, memberTenantIds) = await api.WithScopeAsync(async sp =>
        {
            var db = sp.GetRequiredService<TenantsDbContext>();
            return (await db.Tenants.Select(t => t.Id).ToListAsync(Ct), await db.Memberships.Select(m => m.TenantId).ToListAsync(Ct));
        });
        tenantIds.ShouldBe([otherTenantId]);
        memberTenantIds.ShouldBe([otherTenantId]);
        api.Events.Of<TenantDeleted>().ShouldHaveSingleItem().ShouldBe(new TenantDeleted(tenantId, api.Clock.GetUtcNow()));

        var later = await api.CreateClientFor(userId).GetAsync($"/api/v1/tenants/{tenantId}", Ct);
        later.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Delete_of_an_unknown_tenant_is_404()
    {
        await using var api = new TenantsApiFactory(postgres);

        var response = await api.CreateClientFor(PlatformAdmin(api)).DeleteAsync($"{Path}/{Guid.CreateVersion7()}", Ct);

        response.ShouldBeProblem(HttpStatusCode.NotFound);
        api.Events.Of<TenantDeleted>().ShouldBeEmpty();
    }

    [Fact]
    public async Task Platform_admin_needs_no_membership_in_the_tenant_they_manage()
    {
        await using var api = new TenantsApiFactory(postgres);
        var (_, tenantId) = await api.SignUpAsync("Acme");
        var platformAdmin = PlatformAdmin(api);

        var rename = await api.CreateClientFor(platformAdmin).PutAsJsonAsync($"{Path}/{tenantId}", new RenameTenantRequest("Acme Two"), Ct);
        var view = await api.CreateClientFor(platformAdmin).GetAsync($"/api/v1/tenants/{tenantId}", Ct);

        rename.StatusCode.ShouldBe(HttpStatusCode.OK);
        view.StatusCode.ShouldBe(HttpStatusCode.NotFound);   // platform:admin gives no access inside tenants (F-005)
    }

    private static Guid PlatformAdmin(TenantsApiFactory api)
    {
        var userId = api.AddUser();
        api.Permissions.MakePlatformAdmin(userId);
        return userId;
    }

    private static async Task AssertNoTenantAsync(TenantsApiFactory api, string slug) =>
        (await api.WithScopeAsync(sp => sp.GetRequiredService<TenantsDbContext>().Tenants.AnyAsync(t => t.Slug == slug, Ct))).ShouldBeFalse();
}
