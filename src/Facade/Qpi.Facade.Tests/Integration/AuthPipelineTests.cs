using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Qpi.Facade.Contracts.Models;
using Qpi.Facade.Contracts.Permissions;
using Qpi.Tenants.DataAccess;
using Qpi.Tenants.DataAccess.Entities;
using Qpi.Tests.Common;

namespace Qpi.Facade.Tests.Integration;

/// <summary>
/// F-002 AC 4–7 and removal from a tenant, through the whole pipeline with the real modules and tokens from real logins:
/// authentication → tenant membership middleware (404) → <c>[HasPermission]</c> (403).
/// </summary>
public sealed class AuthPipelineTests(PostgresFixture postgres)
{
    private const string Password = "correct horse battery";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Sign_up_then_login_shows_the_new_tenant_where_the_user_is_quorum_admin()
    {
        await using var api = new QpiApiFactory(postgres);

        var signUp = await api.CreateAnonymousClient().PostAsJsonAsync("/api/v1/auth/sign-up",
            new SignUpRequest("owner@example.com", Password, "Acme Research"), Ct);
        signUp.StatusCode.ShouldBe(HttpStatusCode.Created);
        await api.WhenEventsHandledAsync();  // UserRegistered → tenant; TenantCreated → roles and quorum:admin

        var login = await api.CreateAnonymousClient().PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("owner@example.com", Password), Ct);
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        var client = ClientWith(api, (await login.Content.ReadFromJsonAsync<LoginResponse>(Ct))!.AccessToken);

        var tenant = (await client.GetFromJsonAsync<List<TenantResponse>>("/api/v1/me/tenants", Ct)).ShouldHaveSingleItem();
        tenant.Name.ShouldBe("Acme Research");
        tenant.Slug.ShouldBe("acme-research");

        var permissions = await client.GetFromJsonAsync<MyPermissionsResponse>($"/api/v1/tenants/{tenant.Id}/me/permissions", Ct);
        permissions!.Role.ShouldBe("quorum:admin");
        permissions.Permissions.ShouldContain(PermissionCodes.TenantMembersManage);
    }

    [Fact]
    public async Task One_access_token_works_in_both_of_the_users_tenants()
    {
        await using var api = new QpiApiFactory(postgres);
        var (user, tenantA) = await SignUpAndLoginAsync(api, "user@example.com", "Tenant A");
        var (_, tenantB) = await JoinAsViewerOfNewTenantAsync(api, user, "Tenant B");

        // AC 4: the same token, no tenant in it; each request is checked against the route's tenant.
        (await user.Client.GetAsync($"/api/v1/tenants/{tenantA}/members", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await user.Client.GetAsync($"/api/v1/tenants/{tenantB}/members", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Non_member_gets_the_same_404_for_an_existing_tenant_and_a_random_ID()
    {
        await using var api = new QpiApiFactory(postgres);
        var (user, _) = await SignUpAndLoginAsync(api, "user@example.com", "Tenant A");
        var (_, tenantC) = await SignUpAndLoginAsync(api, "other@example.com", "Tenant C");

        // AC 5
        var existing = await user.Client.GetAsync($"/api/v1/tenants/{tenantC}/members", Ct);
        var random = await user.Client.GetAsync($"/api/v1/tenants/{Guid.CreateVersion7()}/members", Ct);
        var existingWithoutPermissionCheck = await user.Client.GetAsync($"/api/v1/tenants/{tenantC}", Ct);

        existing.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        random.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        existingWithoutPermissionCheck.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        existing.Content.Headers.ContentType?.MediaType.ShouldBe(random.Content.Headers.ContentType?.MediaType);
        (await WithoutTraceIdAsync(existing)).ShouldBe(await WithoutTraceIdAsync(random));
    }

    [Fact]
    public async Task Member_without_the_permission_gets_403()
    {
        await using var api = new QpiApiFactory(postgres);
        var (user, _) = await SignUpAndLoginAsync(api, "user@example.com", "Tenant A");
        var (_, tenantB) = await JoinAsViewerOfNewTenantAsync(api, user, "Tenant B");

        // AC 6: quorum:viewer can list members but not read roles.
        (await user.Client.GetAsync($"/api/v1/tenants/{tenantB}/roles", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Request_without_a_valid_token_is_401_for_existing_and_unknown_tenants()
    {
        await using var api = new QpiApiFactory(postgres);
        var (user, tenantA) = await SignUpAndLoginAsync(api, "user@example.com", "Tenant A");
        var anonymous = api.CreateAnonymousClient();
        var expired = ClientWith(api, user.AccessToken);
        api.Clock.Advance(TimeSpan.FromMinutes(11));

        // AC 7: 401, not the membership middleware's 404.
        (await anonymous.GetAsync($"/api/v1/tenants/{tenantA}/members", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.GetAsync($"/api/v1/tenants/{Guid.CreateVersion7()}/members", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await expired.GetAsync($"/api/v1/tenants/{tenantA}/members", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task After_removal_from_a_tenant_the_next_request_with_the_same_token_is_404()
    {
        await using var api = new QpiApiFactory(postgres);
        var (user, tenantA) = await SignUpAndLoginAsync(api, "user@example.com", "Tenant A");
        var (owner, tenantB) = await JoinAsViewerOfNewTenantAsync(api, user, "Tenant B");
        (await user.Client.GetAsync($"/api/v1/tenants/{tenantB}/members", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await owner.Client.DeleteAsync($"/api/v1/tenants/{tenantB}/members/{user.UserId}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await api.WhenEventsHandledAsync();

        (await user.Client.GetAsync($"/api/v1/tenants/{tenantB}/members", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await user.Client.GetAsync($"/api/v1/tenants/{tenantA}/members", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private sealed record LoggedIn(Guid UserId, string AccessToken, HttpClient Client);

    /// <summary>Signs up through the API, waits for the tenant and its roles, and logs in. Returns the user and their tenant.</summary>
    private static async Task<(LoggedIn User, Guid TenantId)> SignUpAndLoginAsync(QpiApiFactory api, string email, string tenantName)
    {
        var signUp = await api.CreateAnonymousClient().PostAsJsonAsync("/api/v1/auth/sign-up", new SignUpRequest(email, Password, tenantName), Ct);
        signUp.StatusCode.ShouldBe(HttpStatusCode.Created);
        var userId = (await signUp.Content.ReadFromJsonAsync<SignUpResponse>(Ct))!.UserId;
        await api.WhenEventsHandledAsync();

        var login = await api.CreateAnonymousClient().PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, Password), Ct);
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        var accessToken = (await login.Content.ReadFromJsonAsync<LoginResponse>(Ct))!.AccessToken;
        var client = ClientWith(api, accessToken);

        var tenant = (await client.GetFromJsonAsync<List<TenantResponse>>("/api/v1/me/tenants", Ct)).ShouldHaveSingleItem();
        return (new LoggedIn(userId, accessToken, client), tenant.Id);
    }

    /// <summary>
    /// A new owner signs up with their own tenant, then the user joins it as <c>quorum:viewer</c>. Inviting is F-006, so the
    /// membership row is added directly; the role is assigned by the owner through the API.
    /// </summary>
    private static async Task<(LoggedIn Owner, Guid TenantId)> JoinAsViewerOfNewTenantAsync(QpiApiFactory api, LoggedIn user, string tenantName)
    {
        var (owner, tenantId) = await SignUpAndLoginAsync(api, $"owner-{Guid.NewGuid():N}@example.com", tenantName);

        await api.WithScopeAsync(async sp =>
        {
            var db = sp.GetRequiredService<TenantsDbContext>();
            db.Memberships.Add(Membership.Create(tenantId, user.UserId, api.Clock.GetUtcNow()));
            await db.SaveChangesAsync(Ct);
        });

        var roles = await owner.Client.GetFromJsonAsync<List<RoleResponse>>($"/api/v1/tenants/{tenantId}/roles", Ct);
        var viewer = roles!.Single(r => r.Name == "quorum:viewer");
        (await owner.Client.PutAsJsonAsync($"/api/v1/tenants/{tenantId}/members/{user.UserId}/role", new AssignRoleRequest(viewer.Id), Ct))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        return (owner, tenantId);
    }

    /// <summary>The problem body without the per-request <c>traceId</c>.</summary>
    private static async Task<string> WithoutTraceIdAsync(HttpResponseMessage response)
    {
        var problem = (await response.Content.ReadFromJsonAsync<JsonObject>(Ct))!;
        problem.Remove("traceId");
        return problem.ToJsonString();
    }

    private static HttpClient ClientWith(QpiApiFactory api, string accessToken)
    {
        var client = api.CreateAnonymousClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }
}
