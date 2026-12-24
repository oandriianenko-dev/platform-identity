using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Qpi.Facade.Contracts;
using Qpi.Facade.Contracts.Models;
using Qpi.Facade.Contracts.Permissions;
using Qpi.Permissions.Contracts;
using Qpi.Permissions.Contracts.Models;
using Qpi.Permissions.DataAccess;
using Qpi.Permissions.DataAccess.Entities;
using Qpi.Permissions.Tests.Support;
using Qpi.Tenants.Events.Contracts;
using Qpi.Tests.Common;

namespace Qpi.Permissions.Tests.Integration;

/// <summary>F-005 acceptance criteria and test plan, through the real API on a fresh database.</summary>
public sealed class PermissionMatrixTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly string[] AllTenantCodes =
        PermissionCodes.All.Where(p => p.Scope == PermissionScope.Tenant).Select(p => p.Code).Order(StringComparer.Ordinal).ToArray();

    // AC1
    [Fact]
    public async Task TenantCreated_copies_the_default_roles_and_makes_the_admin_user_quorum_admin()
    {
        await using var api = new PermissionsApiFactory(postgres);
        var adminId = Guid.CreateVersion7();

        var tenantId = await api.CreateTenantAsync(adminId);

        var roles = await RolesInDbAsync(api, tenantId);
        roles.Select(r => r.Name).ShouldBe(["quorum:admin", "quorum:editor", "quorum:viewer"], ignoreOrder: true);
        roles.Single(r => r.Name == "quorum:admin").ShouldSatisfyAllConditions(
            r => r.IsSystem.ShouldBeTrue(),
            r => r.Permissions.ShouldBeEmpty());
        roles.Single(r => r.Name == "quorum:editor").Permissions.Select(p => p.PermissionCode).ShouldBe([PermissionCodes.TenantMembersRead]);
        roles.Single(r => r.Name == "quorum:viewer").Permissions.Select(p => p.PermissionCode).ShouldBe([PermissionCodes.TenantMembersRead]);

        var mine = await GetMyPermissionsAsync(api, adminId, tenantId);
        mine.Role.ShouldBe("quorum:admin");
    }

    // AC2
    [Fact]
    public async Task TenantCreated_handled_twice_duplicates_nothing()
    {
        await using var api = new PermissionsApiFactory(postgres);
        var adminId = Guid.CreateVersion7();
        var tenantId = await api.CreateTenantAsync(adminId);

        await api.PublishAndWaitAsync(new TenantCreated(tenantId, adminId, api.Clock.GetUtcNow()));

        (await RolesInDbAsync(api, tenantId)).Count.ShouldBe(3);
        (await api.WithScopeAsync(sp => sp.GetRequiredService<PermissionsDbContext>().MemberRoles.CountAsync(m => m.TenantId == tenantId, Ct)))
            .ShouldBe(1);
    }

    // AC10, AC8 (every tenant-wide permission)
    [Fact]
    public async Task Me_permissions_for_quorum_admin_lists_every_tenant_wide_code()
    {
        await using var api = new PermissionsApiFactory(postgres);
        var adminId = Guid.CreateVersion7();
        var tenantId = await api.CreateTenantAsync(adminId);

        var mine = await GetMyPermissionsAsync(api, adminId, tenantId);

        mine.Permissions.ShouldBe(AllTenantCodes);
    }

    // AC8: including ones added in future releases
    [Fact]
    public async Task Quorum_admin_gets_a_permission_added_to_the_catalogue_later()
    {
        await using var api = new PermissionsApiFactory(postgres);
        var adminId = Guid.CreateVersion7();
        var tenantId = await api.CreateTenantAsync(adminId);

        await api.WithScopeAsync(sp => sp.GetRequiredService<IPermissionCatalogueService>().SyncAsync(
            [new CatalogueEntry("quorum.questionnaire.publish", CatalogueScope.Tenant, "Publish questionnaires")], Ct));

        (await GetMyPermissionsAsync(api, adminId, tenantId)).Permissions.ShouldContain("quorum.questionnaire.publish");
        (await HasPermissionAsync(api, adminId, tenantId, "quorum.questionnaire.publish")).ShouldBeTrue();
    }

    // AC10
    [Fact]
    public async Task Me_permissions_for_a_member_lists_their_role_codes_and_a_non_member_gets_404()
    {
        await using var api = new PermissionsApiFactory(postgres);
        var adminId = Guid.CreateVersion7();
        var tenantId = await api.CreateTenantAsync(adminId);
        var viewerId = api.AddMember(tenantId);
        await AssignAsync(api, adminId, tenantId, viewerId, await RoleIdAsync(api, tenantId, "quorum:viewer"));

        var mine = await GetMyPermissionsAsync(api, viewerId, tenantId);
        mine.Role.ShouldBe("quorum:viewer");
        mine.Permissions.ShouldBe([PermissionCodes.TenantMembersRead]);

        var outsider = await api.CreateClientFor(Guid.CreateVersion7()).GetAsync($"/api/v1/tenants/{tenantId}/me/permissions", Ct);
        outsider.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Me_permissions_without_a_token_is_401()
    {
        await using var api = new PermissionsApiFactory(postgres);

        var response = await api.CreateAnonymousClient().GetAsync($"/api/v1/tenants/{Guid.CreateVersion7()}/me/permissions", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task The_catalogue_lists_only_tenant_wide_permissions()
    {
        await using var api = new PermissionsApiFactory(postgres);
        var adminId = Guid.CreateVersion7();
        var tenantId = await api.CreateTenantAsync(adminId);

        var catalogue = await api.CreateClientFor(adminId)
            .GetFromJsonAsync<List<PermissionResponse>>($"/api/v1/tenants/{tenantId}/permissions", Ct) ?? [];

        catalogue.Select(p => p.Code).ShouldBe(AllTenantCodes);
        catalogue.ShouldAllBe(p => !string.IsNullOrEmpty(p.Description));
    }

    // AC4
    [Fact]
    public async Task A_created_role_exists_in_that_tenant_only()
    {
        await using var api = new PermissionsApiFactory(postgres);
        var adminA = Guid.CreateVersion7();
        var adminB = Guid.CreateVersion7();
        var tenantA = await api.CreateTenantAsync(adminA);
        var tenantB = await api.CreateTenantAsync(adminB);

        var response = await api.CreateClientFor(adminA).PostAsJsonAsync($"/api/v1/tenants/{tenantA}/roles",
            new RoleRequest("Reviewers", [PermissionCodes.TenantRolesRead, PermissionCodes.TenantMembersRead]), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var role = (await response.Content.ReadFromJsonAsync<RoleResponse>(Ct))!;
        role.Name.ShouldBe("Reviewers");
        role.IsSystem.ShouldBeFalse();
        role.Permissions.ShouldBe([PermissionCodes.TenantMembersRead, PermissionCodes.TenantRolesRead]);

        (await GetRolesAsync(api, adminA, tenantA)).Select(r => r.Name).ShouldContain("Reviewers");
        (await GetRolesAsync(api, adminB, tenantB)).Select(r => r.Name).ShouldNotContain("Reviewers");
    }

    [Fact]
    public async Task Creating_a_role_with_a_taken_name_is_409()
    {
        await using var api = new PermissionsApiFactory(postgres);
        var adminId = Guid.CreateVersion7();
        var tenantId = await api.CreateTenantAsync(adminId);
        var client = api.CreateClientFor(adminId);
        (await client.PostAsJsonAsync($"/api/v1/tenants/{tenantId}/roles", new RoleRequest("Reviewers", []), Ct)).EnsureSuccessStatusCode();

        var response = await client.PostAsJsonAsync($"/api/v1/tenants/{tenantId}/roles", new RoleRequest("Reviewers", []), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }

    // AC11 and reserved prefixes
    [Theory]
    [InlineData("Ops", PermissionCodes.PlatformTenantsDelete)]
    [InlineData("Ops", "no.such.permission")]
    [InlineData("quorum:ops", PermissionCodes.TenantMembersRead)]
    [InlineData("platform:ops", PermissionCodes.TenantMembersRead)]
    [InlineData("x", PermissionCodes.TenantMembersRead)]
    public async Task Creating_a_role_with_a_bad_name_or_code_is_400(string name, string code)
    {
        await using var api = new PermissionsApiFactory(postgres);
        var adminId = Guid.CreateVersion7();
        var tenantId = await api.CreateTenantAsync(adminId);

        var response = await api.CreateClientFor(adminId).PostAsJsonAsync($"/api/v1/tenants/{tenantId}/roles", new RoleRequest(name, [code]), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await GetRolesAsync(api, adminId, tenantId)).Count.ShouldBe(3);
    }

    // AC11
    [Fact]
    public async Task Updating_a_role_with_a_platform_wide_code_is_400()
    {
        await using var api = new PermissionsApiFactory(postgres);
        var adminId = Guid.CreateVersion7();
        var tenantId = await api.CreateTenantAsync(adminId);
        var editorRoleId = await RoleIdAsync(api, tenantId, "quorum:editor");

        var response = await api.CreateClientFor(adminId).PutAsJsonAsync($"/api/v1/tenants/{tenantId}/roles/{editorRoleId}",
            new RoleRequest("quorum:editor", [PermissionCodes.PlatformTenantsCreate]), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Renaming_a_role_to_a_reserved_name_is_400()
    {
        await using var api = new PermissionsApiFactory(postgres);
        var adminId = Guid.CreateVersion7();
        var tenantId = await api.CreateTenantAsync(adminId);
        var editorRoleId = await RoleIdAsync(api, tenantId, "quorum:editor");

        var response = await api.CreateClientFor(adminId).PutAsJsonAsync($"/api/v1/tenants/{tenantId}/roles/{editorRoleId}",
            new RoleRequest("quorum:writer", [PermissionCodes.TenantMembersRead]), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    // AC3
    [Fact]
    public async Task Changing_a_default_role_in_tenant_A_does_not_affect_tenant_B()
    {
        await using var api = new PermissionsApiFactory(postgres);
        var adminA = Guid.CreateVersion7();
        var adminB = Guid.CreateVersion7();
        var tenantA = await api.CreateTenantAsync(adminA);
        var tenantB = await api.CreateTenantAsync(adminB);
        var editorA = api.AddMember(tenantA);
        var editorB = api.AddMember(tenantB);
        await AssignAsync(api, adminA, tenantA, editorA, await RoleIdAsync(api, tenantA, "quorum:editor"));
        await AssignAsync(api, adminB, tenantB, editorB, await RoleIdAsync(api, tenantB, "quorum:editor"));

        var update = await api.CreateClientFor(adminA).PutAsJsonAsync($"/api/v1/tenants/{tenantA}/roles/{await RoleIdAsync(api, tenantA, "quorum:editor")}",
            new RoleRequest("quorum:editor", [PermissionCodes.TenantMembersRead, PermissionCodes.TenantRolesRead]), Ct);
        update.StatusCode.ShouldBe(HttpStatusCode.OK);

        (await api.CreateClientFor(editorA).GetAsync($"/api/v1/tenants/{tenantA}/roles", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await api.CreateClientFor(editorB).GetAsync($"/api/v1/tenants/{tenantB}/roles", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    // AC6
    [Fact]
    public async Task Removing_a_permission_from_a_role_denies_the_next_request_with_the_same_token()
    {
        await using var api = new PermissionsApiFactory(postgres);
        var adminId = Guid.CreateVersion7();
        var tenantId = await api.CreateTenantAsync(adminId);
        var admin = api.CreateClientFor(adminId);
        var created = await admin.PostAsJsonAsync($"/api/v1/tenants/{tenantId}/roles", new RoleRequest("Reviewers", [PermissionCodes.TenantRolesRead]), Ct);
        var role = (await created.Content.ReadFromJsonAsync<RoleResponse>(Ct))!;
        var memberId = api.AddMember(tenantId);
        await AssignAsync(api, adminId, tenantId, memberId, role.Id);
        var member = api.CreateClientFor(memberId);
        (await member.GetAsync($"/api/v1/tenants/{tenantId}/roles", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await admin.PutAsJsonAsync($"/api/v1/tenants/{tenantId}/roles/{role.Id}", new RoleRequest("Reviewers", []), Ct))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        (await member.GetAsync($"/api/v1/tenants/{tenantId}/roles", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    // AC5
    [Fact]
    public async Task Assigning_a_new_role_replaces_the_old_one()
    {
        await using var api = new PermissionsApiFactory(postgres);
        var adminId = Guid.CreateVersion7();
        var tenantId = await api.CreateTenantAsync(adminId);
        var memberId = api.AddMember(tenantId);
        await AssignAsync(api, adminId, tenantId, memberId, await RoleIdAsync(api, tenantId, "quorum:viewer"));

        var editorRoleId = await RoleIdAsync(api, tenantId, "quorum:editor");
        await AssignAsync(api, adminId, tenantId, memberId, editorRoleId);

        var assignments = await api.WithScopeAsync(sp => sp.GetRequiredService<PermissionsDbContext>().MemberRoles
            .Where(m => m.TenantId == tenantId && m.UserId == memberId).ToListAsync(Ct));
        assignments.ShouldHaveSingleItem().RoleId.ShouldBe(editorRoleId);
        (await GetMyPermissionsAsync(api, memberId, tenantId)).Role.ShouldBe("quorum:editor");
    }

    [Fact]
    public async Task Assigning_a_role_to_a_non_member_is_404()
    {
        await using var api = new PermissionsApiFactory(postgres);
        var adminId = Guid.CreateVersion7();
        var tenantId = await api.CreateTenantAsync(adminId);

        var response = await api.CreateClientFor(adminId).PutAsJsonAsync($"/api/v1/tenants/{tenantId}/members/{Guid.CreateVersion7()}/role",
            new AssignRoleRequest(await RoleIdAsync(api, tenantId, "quorum:viewer")), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    // AC7
    [Fact]
    public async Task Reassigning_the_last_quorum_admin_away_is_409_but_works_when_another_admin_exists()
    {
        await using var api = new PermissionsApiFactory(postgres);
        var adminId = Guid.CreateVersion7();
        var tenantId = await api.CreateTenantAsync(adminId);
        var viewerRoleId = await RoleIdAsync(api, tenantId, "quorum:viewer");
        var client = api.CreateClientFor(adminId);

        var demote = await client.PutAsJsonAsync($"/api/v1/tenants/{tenantId}/members/{adminId}/role", new AssignRoleRequest(viewerRoleId), Ct);
        demote.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await IsLastAdminAsync(api, tenantId, adminId)).ShouldBeTrue();

        var secondAdmin = api.AddMember(tenantId);
        await AssignAsync(api, adminId, tenantId, secondAdmin, await RoleIdAsync(api, tenantId, "quorum:admin"));
        (await IsLastAdminAsync(api, tenantId, adminId)).ShouldBeFalse();

        (await client.PutAsJsonAsync($"/api/v1/tenants/{tenantId}/members/{adminId}/role", new AssignRoleRequest(viewerRoleId), Ct))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await IsLastAdminAsync(api, tenantId, secondAdmin)).ShouldBeTrue();
    }

    // AC8
    [Fact]
    public async Task Editing_renaming_or_deleting_quorum_admin_is_409()
    {
        await using var api = new PermissionsApiFactory(postgres);
        var adminId = Guid.CreateVersion7();
        var tenantId = await api.CreateTenantAsync(adminId);
        var adminRoleId = await RoleIdAsync(api, tenantId, "quorum:admin");
        var client = api.CreateClientFor(adminId);

        (await client.PutAsJsonAsync($"/api/v1/tenants/{tenantId}/roles/{adminRoleId}", new RoleRequest("quorum:admin", [PermissionCodes.TenantMembersRead]), Ct))
            .StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await client.PutAsJsonAsync($"/api/v1/tenants/{tenantId}/roles/{adminRoleId}", new RoleRequest("Owners", []), Ct))
            .StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await client.DeleteAsync($"/api/v1/tenants/{tenantId}/roles/{adminRoleId}", Ct))
            .StatusCode.ShouldBe(HttpStatusCode.Conflict);

        (await GetMyPermissionsAsync(api, adminId, tenantId)).Permissions.ShouldBe(AllTenantCodes);
    }

    // AC9
    [Fact]
    public async Task Deleting_a_role_in_use_is_409_and_an_unused_role_is_deleted()
    {
        await using var api = new PermissionsApiFactory(postgres);
        var adminId = Guid.CreateVersion7();
        var tenantId = await api.CreateTenantAsync(adminId);
        var viewerRoleId = await RoleIdAsync(api, tenantId, "quorum:viewer");
        var editorRoleId = await RoleIdAsync(api, tenantId, "quorum:editor");
        await AssignAsync(api, adminId, tenantId, api.AddMember(tenantId), viewerRoleId);
        var client = api.CreateClientFor(adminId);

        (await client.DeleteAsync($"/api/v1/tenants/{tenantId}/roles/{viewerRoleId}", Ct)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await client.DeleteAsync($"/api/v1/tenants/{tenantId}/roles/{editorRoleId}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await GetRolesAsync(api, adminId, tenantId)).Select(r => r.Name).ShouldBe(["quorum:admin", "quorum:viewer"]);
    }

    [Fact]
    public async Task A_role_from_another_tenant_is_404_everywhere_a_role_id_is_taken()
    {
        await using var api = new PermissionsApiFactory(postgres);
        var adminA = Guid.CreateVersion7();
        var tenantA = await api.CreateTenantAsync(adminA);
        var tenantB = await api.CreateTenantAsync(Guid.CreateVersion7());
        var foreignRoleId = await RoleIdAsync(api, tenantB, "quorum:viewer");
        var memberId = api.AddMember(tenantA);
        var client = api.CreateClientFor(adminA);

        (await client.PutAsJsonAsync($"/api/v1/tenants/{tenantA}/roles/{foreignRoleId}", new RoleRequest("Renamed", []), Ct))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.DeleteAsync($"/api/v1/tenants/{tenantA}/roles/{foreignRoleId}", Ct))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.PutAsJsonAsync($"/api/v1/tenants/{tenantA}/members/{memberId}/role", new AssignRoleRequest(foreignRoleId), Ct))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await RolesInDbAsync(api, tenantB)).Select(r => r.Name).ShouldContain("quorum:viewer");
    }

    // AC12
    [Fact]
    public async Task TenantDeleted_removes_the_tenants_roles_role_permissions_and_assignments()
    {
        await using var api = new PermissionsApiFactory(postgres);
        var tenantId = await api.CreateTenantAsync(Guid.CreateVersion7());
        var otherTenantId = await api.CreateTenantAsync(Guid.CreateVersion7());

        await api.PublishAndWaitAsync(new TenantDeleted(tenantId, api.Clock.GetUtcNow()));

        await api.WithScopeAsync(async sp =>
        {
            var db = sp.GetRequiredService<PermissionsDbContext>();
            (await db.Roles.CountAsync(r => r.TenantId == tenantId, Ct)).ShouldBe(0);
            (await db.MemberRoles.CountAsync(m => m.TenantId == tenantId, Ct)).ShouldBe(0);
            (await db.RolePermissions.CountAsync(rp => !db.Roles.Any(r => r.Id == rp.RoleId), Ct)).ShouldBe(0);
            (await db.Roles.CountAsync(r => r.TenantId == otherTenantId, Ct)).ShouldBe(3);
        });
    }

    // AC12
    [Fact]
    public async Task MemberRemoved_removes_only_that_members_assignment()
    {
        await using var api = new PermissionsApiFactory(postgres);
        var adminId = Guid.CreateVersion7();
        var tenantId = await api.CreateTenantAsync(adminId);
        var memberId = api.AddMember(tenantId);
        await AssignAsync(api, adminId, tenantId, memberId, await RoleIdAsync(api, tenantId, "quorum:viewer"));

        await api.PublishAndWaitAsync(new MemberRemoved(tenantId, memberId, api.Clock.GetUtcNow()));

        var remaining = await api.WithScopeAsync(sp => sp.GetRequiredService<PermissionsDbContext>().MemberRoles
            .Where(m => m.TenantId == tenantId).Select(m => m.UserId).ToListAsync(Ct));
        remaining.ShouldBe([adminId]);
    }

    [Fact]
    public async Task Platform_permissions_are_granted_only_to_configured_platform_admins_and_give_no_tenant_access()
    {
        var platformAdminId = Guid.CreateVersion7();
        await using var api = new PermissionsApiFactory(postgres, new Dictionary<string, string?> { ["PlatformAdmins:UserIds:0"] = platformAdminId.ToString() });
        var tenantId = await api.CreateTenantAsync(Guid.CreateVersion7());

        await api.WithScopeAsync(async sp =>
        {
            var permissions = sp.GetRequiredService<IPermissionFacade>();
            (await permissions.HasPlatformPermissionAsync(platformAdminId, PermissionCodes.PlatformTenantsDelete, Ct)).ShouldBeTrue();
            (await permissions.HasPlatformPermissionAsync(platformAdminId, PermissionCodes.TenantMembersRead, Ct)).ShouldBeFalse();
            (await permissions.HasPlatformPermissionAsync(Guid.CreateVersion7(), PermissionCodes.PlatformTenantsDelete, Ct)).ShouldBeFalse();
            (await permissions.HasPermissionAsync(platformAdminId, tenantId, PermissionCodes.TenantRolesRead, Ct)).ShouldBeFalse();
        });

        (await api.CreateClientFor(platformAdminId).GetAsync($"/api/v1/tenants/{tenantId}/roles", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_member_with_no_role_has_no_permissions()
    {
        await using var api = new PermissionsApiFactory(postgres);
        var tenantId = await api.CreateTenantAsync(Guid.CreateVersion7());
        var memberId = api.AddMember(tenantId);

        var mine = await GetMyPermissionsAsync(api, memberId, tenantId);

        mine.Role.ShouldBeNull();
        mine.Permissions.ShouldBeEmpty();
        (await api.CreateClientFor(memberId).GetAsync($"/api/v1/tenants/{tenantId}/roles", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private static Task<List<Role>> RolesInDbAsync(PermissionsApiFactory api, Guid tenantId) =>
        api.WithScopeAsync(sp => sp.GetRequiredService<PermissionsDbContext>().Roles
            .Include(r => r.Permissions).Where(r => r.TenantId == tenantId).ToListAsync(Ct));

    private static async Task<Guid> RoleIdAsync(PermissionsApiFactory api, Guid tenantId, string name) =>
        (await RolesInDbAsync(api, tenantId)).Single(r => r.Name == name).Id;

    private static async Task<List<RoleResponse>> GetRolesAsync(PermissionsApiFactory api, Guid userId, Guid tenantId) =>
        (await api.CreateClientFor(userId).GetFromJsonAsync<List<RoleResponse>>($"/api/v1/tenants/{tenantId}/roles", Ct))!;

    private static async Task<MyPermissionsResponse> GetMyPermissionsAsync(PermissionsApiFactory api, Guid userId, Guid tenantId) =>
        (await api.CreateClientFor(userId).GetFromJsonAsync<MyPermissionsResponse>($"/api/v1/tenants/{tenantId}/me/permissions", Ct))!;

    private static async Task AssignAsync(PermissionsApiFactory api, Guid actorId, Guid tenantId, Guid userId, Guid roleId)
    {
        var response = await api.CreateClientFor(actorId)
            .PutAsJsonAsync($"/api/v1/tenants/{tenantId}/members/{userId}/role", new AssignRoleRequest(roleId), Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private static Task<bool> HasPermissionAsync(PermissionsApiFactory api, Guid userId, Guid tenantId, string code) =>
        api.WithScopeAsync(sp => sp.GetRequiredService<IPermissionFacade>().HasPermissionAsync(userId, tenantId, code, Ct));

    private static Task<bool> IsLastAdminAsync(PermissionsApiFactory api, Guid tenantId, Guid userId) =>
        api.WithScopeAsync(sp => sp.GetRequiredService<IAdminGuardService>().IsLastAdminAsync(tenantId, userId, Ct));
}
