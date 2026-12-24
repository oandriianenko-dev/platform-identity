using System.Net;
using System.Net.Http.Json;
using Qpi.Facade.Contracts.Models;
using Qpi.Facade.Contracts.Permissions;
using Qpi.Tenants.Events.Contracts;
using Qpi.Tenants.Tests.Support;
using Qpi.Tests.Common;

namespace Qpi.Tenants.Tests.Integration;

/// <summary>F-004 AC7, AC10, AC11: my tenants, viewing a tenant, and its members.</summary>
public sealed class TenantMembersTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task My_tenants_lists_every_tenant_the_user_belongs_to()
    {
        await using var api = new TenantsApiFactory(postgres);
        var (userId, tenantA) = await api.SignUpAsync("Tenant A");
        var (_, tenantB) = await api.SignUpAsync("Tenant B");
        await api.SignUpAsync("Tenant C");
        await api.AddMembershipAsync(tenantB, userId);

        var mine = await api.CreateClientFor(userId).GetFromJsonAsync<List<TenantResponse>>("/api/v1/me/tenants", Ct);

        mine.ShouldBe([new TenantResponse(tenantA, "Tenant A", "tenant-a"), new TenantResponse(tenantB, "Tenant B", "tenant-b")]);
    }

    [Fact]
    public async Task My_tenants_is_empty_for_a_user_with_no_tenant()
    {
        await using var api = new TenantsApiFactory(postgres);
        await api.SignUpAsync("Acme");

        var response = await api.CreateClientFor(api.AddUser()).GetAsync("/api/v1/me/tenants", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<List<TenantResponse>>(Ct)).ShouldBeEmpty();
    }

    [Fact]
    public async Task My_tenants_without_a_token_is_401()
    {
        await using var api = new TenantsApiFactory(postgres);

        var response = await api.CreateAnonymousClient().GetAsync("/api/v1/me/tenants", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Member_views_the_tenant()
    {
        await using var api = new TenantsApiFactory(postgres);
        var (userId, tenantId) = await api.SignUpAsync("Acme & Co.");

        var tenant = await api.CreateClientFor(userId).GetFromJsonAsync<TenantDetailsResponse>($"/api/v1/tenants/{tenantId}", Ct);

        tenant.ShouldBe(new TenantDetailsResponse(tenantId, "Acme & Co.", "acme-co", api.Clock.GetUtcNow()));
    }

    [Fact]
    public async Task Non_member_viewing_a_tenant_gets_404()
    {
        await using var api = new TenantsApiFactory(postgres);
        var (_, tenantId) = await api.SignUpAsync("Acme");

        var response = await api.CreateClientFor(api.AddUser()).GetAsync($"/api/v1/tenants/{tenantId}", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Member_with_the_permission_lists_members_with_their_emails()
    {
        await using var api = new TenantsApiFactory(postgres);
        var (userId, tenantId) = await api.SignUpAsync("Acme", "owner@example.com");
        api.Clock.Advance(TimeSpan.FromMinutes(5));
        var otherId = await api.AddMemberAsync(tenantId, "member@example.com");
        api.Permissions.Grant(userId, tenantId, PermissionCodes.TenantMembersRead);

        var members = await api.CreateClientFor(userId).GetFromJsonAsync<List<MemberResponse>>($"/api/v1/tenants/{tenantId}/members", Ct);

        members.ShouldBe(
        [
            new MemberResponse(userId, "owner@example.com", api.Clock.GetUtcNow().AddMinutes(-5)),
            new MemberResponse(otherId, "member@example.com", api.Clock.GetUtcNow()),
        ]);
    }

    [Fact]
    public async Task Member_without_the_permission_gets_403_listing_or_removing_members()
    {
        await using var api = new TenantsApiFactory(postgres);
        var (ownerId, tenantId) = await api.SignUpAsync("Acme");
        var memberId = await api.AddMemberAsync(tenantId);
        var client = api.CreateClientFor(memberId);

        var list = await client.GetAsync($"/api/v1/tenants/{tenantId}/members", Ct);
        var remove = await client.DeleteAsync($"/api/v1/tenants/{tenantId}/members/{ownerId}", Ct);

        list.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        remove.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Non_member_gets_404_on_members_even_with_the_permission_elsewhere()
    {
        await using var api = new TenantsApiFactory(postgres);
        var (_, tenantId) = await api.SignUpAsync("Acme");
        var outsider = api.AddUser();
        api.Permissions.Grant(outsider, tenantId, PermissionCodes.TenantMembersRead);

        var response = await api.CreateClientFor(outsider).GetAsync($"/api/v1/tenants/{tenantId}/members", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Removed_member_gets_404_next_time_and_MemberRemoved_is_published()
    {
        await using var api = new TenantsApiFactory(postgres);
        var (adminId, tenantId) = await api.SignUpAsync("Acme");
        var memberId = await api.AddMemberAsync(tenantId);
        api.Permissions.GrantTenantAdmin(adminId, tenantId);
        api.Permissions.GrantTenantAdmin(memberId, tenantId);
        var memberClient = api.CreateClientFor(memberId);   // the token stays valid after removal
        (await memberClient.GetAsync($"/api/v1/tenants/{tenantId}", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var response = await api.CreateClientFor(adminId).DeleteAsync($"/api/v1/tenants/{tenantId}/members/{memberId}", Ct);
        await api.WhenEventsHandledAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        api.Events.Of<MemberRemoved>().ShouldHaveSingleItem().ShouldBe(new MemberRemoved(tenantId, memberId, api.Clock.GetUtcNow()));
        (await memberClient.GetAsync($"/api/v1/tenants/{tenantId}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await memberClient.GetAsync($"/api/v1/tenants/{tenantId}/members", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await memberClient.GetFromJsonAsync<List<TenantResponse>>("/api/v1/me/tenants", Ct)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Removing_yourself_is_403()
    {
        await using var api = new TenantsApiFactory(postgres);
        var (adminId, tenantId) = await api.SignUpAsync("Acme");
        api.Permissions.GrantTenantAdmin(adminId, tenantId);

        var response = await api.CreateClientFor(adminId).DeleteAsync($"/api/v1/tenants/{tenantId}/members/{adminId}", Ct);

        response.ShouldBeProblem(HttpStatusCode.Forbidden);
        (await api.CreateClientFor(adminId).GetAsync($"/api/v1/tenants/{tenantId}", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Removing_the_last_quorum_admin_is_409()
    {
        await using var api = new TenantsApiFactory(postgres);
        var (adminId, tenantId) = await api.SignUpAsync("Acme");
        var managerId = await api.AddMemberAsync(tenantId);
        api.Permissions.Grant(managerId, tenantId, PermissionCodes.TenantMembersManage);
        api.AdminGuard.MarkLastAdmin(tenantId, adminId);

        var response = await api.CreateClientFor(managerId).DeleteAsync($"/api/v1/tenants/{tenantId}/members/{adminId}", Ct);
        await api.WhenEventsHandledAsync();

        response.ShouldBeProblem(HttpStatusCode.Conflict);
        api.Events.Of<MemberRemoved>().ShouldBeEmpty();
        (await api.CreateClientFor(adminId).GetAsync($"/api/v1/tenants/{tenantId}", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Removing_a_user_who_is_not_a_member_is_404()
    {
        await using var api = new TenantsApiFactory(postgres);
        var (adminId, tenantId) = await api.SignUpAsync("Acme");
        api.Permissions.GrantTenantAdmin(adminId, tenantId);

        var response = await api.CreateClientFor(adminId).DeleteAsync($"/api/v1/tenants/{tenantId}/members/{api.AddUser()}", Ct);

        response.ShouldBeProblem(HttpStatusCode.NotFound);
    }
}
