using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Qpi.Identity.DataAccess;
using Qpi.Identity.DataAccess.Entities;
using Qpi.Identity.Tests.Support;
using Qpi.Tests.Common;

namespace Qpi.Identity.Tests.Integration;

/// <summary>F-003 test plan (rotation, reuse detection, expiry, logout, concurrency, tenants), against the real API and Postgres.</summary>
public sealed class RefreshTests(PostgresFixture postgres)
{
    private const string Email = "user@example.com";
    private const string Password = "correct horse battery";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Refresh_rotates_the_token_old_one_is_refused_and_new_one_lives_7_days_from_now()
    {
        await using var api = await NewApiWithUserAsync();
        var (_, first) = await LoginTokensAsync(api);
        api.Clock.Advance(TimeSpan.FromDays(3));
        var now = api.Clock.GetUtcNow();

        var response = await RefreshAsync(api, first);

        // AC 1
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        body.EnumerateObject().Select(p => p.Name).ShouldBe(["accessToken", "refreshToken", "expiresIn"]);
        body.GetProperty("expiresIn").GetInt32().ShouldBe(600);
        var accessToken = new JsonWebToken(body.GetProperty("accessToken").GetString());
        accessToken.Subject.ShouldBe((await api.UsersAsync()).Single().Id.ToString());
        accessToken.IssuedAt.ShouldBe(now.UtcDateTime);
        (accessToken.ValidTo - accessToken.IssuedAt).ShouldBe(TimeSpan.FromMinutes(10));

        var second = body.GetProperty("refreshToken").GetString()!;
        second.ShouldNotBe(first);
        var tokens = await RefreshTokensAsync(api);
        tokens.Count.ShouldBe(2);
        var old = tokens.Single(t => t.ConsumedAt != null);
        var rotated = tokens.Single(t => t.ConsumedAt == null);
        old.ConsumedAt.ShouldBe(now);
        old.RevokedAt.ShouldBeNull();
        rotated.FamilyId.ShouldBe(old.FamilyId);
        rotated.UserId.ShouldBe(old.UserId);
        rotated.CreatedAt.ShouldBe(now);
        rotated.ExpiresAt.ShouldBe(now.AddDays(7));
        rotated.RevokedAt.ShouldBeNull();

        // The new access token works, and the new refresh token can be refreshed in turn.
        var client = api.CreateAnonymousClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken.EncodedToken);
        (await client.GetAsync("/api/v1/me/tenants", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await RefreshAsync(api, second)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Reusing_a_consumed_token_is_401_and_revokes_the_whole_family_but_not_other_sessions()
    {
        await using var api = await NewApiWithUserAsync();
        var (_, stolen) = await LoginTokensAsync(api);
        var (_, otherSession) = await LoginTokensAsync(api);
        var legitimate = await RefreshTokenOfAsync(await RefreshAsync(api, stolen));
        api.Clock.Advance(TimeSpan.FromMinutes(5));

        var reuse = await RefreshAsync(api, stolen);

        // AC 2
        reuse.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        reuse.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        var tokens = await RefreshTokensAsync(api);
        var familyId = tokens.Single(t => t.ConsumedAt != null).FamilyId;
        tokens.Where(t => t.FamilyId == familyId).ShouldAllBe(t => t.RevokedAt == api.Clock.GetUtcNow());
        tokens.Where(t => t.FamilyId != familyId).ShouldAllBe(t => t.RevokedAt == null);

        (await RefreshAsync(api, legitimate)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);  // must log in again
        (await RefreshAsync(api, otherSession)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Token_works_until_7_days_after_its_creation_and_is_401_from_then_on()
    {
        await using var api = await NewApiWithUserAsync();
        var (_, early) = await LoginTokensAsync(api);
        var (_, late) = await LoginTokensAsync(api);

        api.Clock.Advance(TimeSpan.FromDays(7) - TimeSpan.FromSeconds(1));
        (await RefreshAsync(api, early)).StatusCode.ShouldBe(HttpStatusCode.OK);

        api.Clock.Advance(TimeSpan.FromSeconds(1));
        var expired = await RefreshAsync(api, late);

        // AC 3
        expired.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        expired.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
    }

    [Fact]
    public async Task Token_is_401_after_logout()
    {
        await using var api = await NewApiWithUserAsync();
        var (accessToken, refreshToken) = await LoginTokensAsync(api);
        (await LogoutAsync(api, accessToken, refreshToken)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var response = await RefreshAsync(api, refreshToken);

        // AC 4
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await RefreshTokensAsync(api)).ShouldHaveSingleItem().ConsumedAt.ShouldBeNull();
    }

    [Fact]
    public async Task Logout_with_an_already_used_token_is_a_no_op_and_the_current_token_keeps_working()
    {
        await using var api = await NewApiWithUserAsync();
        var (accessToken, first) = await LoginTokensAsync(api);
        var second = await RefreshTokenOfAsync(await RefreshAsync(api, first));

        (await LogoutAsync(api, accessToken, first)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await RefreshTokensAsync(api)).ShouldAllBe(t => t.RevokedAt == null);
        (await RefreshAsync(api, second)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Concurrent_refreshes_with_the_same_token_let_exactly_one_succeed_and_the_rest_count_as_reuse()
    {
        await using var api = await NewApiWithUserAsync();
        var (_, refreshToken) = await LoginTokensAsync(api);

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => RefreshAsync(api, refreshToken)));

        // AC 5
        responses.Count(r => r.StatusCode == HttpStatusCode.OK).ShouldBe(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.Unauthorized).ShouldBe(4);
        var winner = await RefreshTokenOfAsync(responses.Single(r => r.StatusCode == HttpStatusCode.OK));
        (await RefreshTokensAsync(api)).Count.ShouldBe(2);  // only the winner inserted a token
        (await RefreshAsync(api, winner)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);  // the losers revoked its family
    }

    [Fact]
    public async Task Refresh_still_works_after_removal_from_a_tenant_and_the_next_tenant_request_is_404()
    {
        await using var api = new SignUpApiFactory(postgres);
        (await api.SignUpAsync("owner@example.com", Password, "Owner Tenant")).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await api.SignUpAsync(Email, Password, "Member Tenant")).StatusCode.ShouldBe(HttpStatusCode.Created);
        await api.WhenEventsHandledAsync();  // tenants and their admin roles are created from UserRegistered
        var (ownerAccess, _) = await LoginTokensAsync(api, "owner@example.com");
        var (memberAccess, memberRefresh) = await LoginTokensAsync(api);
        var ownerTenantId = (await MyTenantIdsAsync(api, ownerAccess)).Single();
        var memberId = new JsonWebToken(memberAccess).Subject;
        await AddMembershipAsync(api, ownerTenantId, Guid.Parse(memberId));
        (await GetTenantAsync(api, memberAccess, ownerTenantId)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var owner = Bearer(api, ownerAccess);
        (await owner.DeleteAsync($"/api/v1/tenants/{ownerTenantId}/members/{memberId}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await api.WhenEventsHandledAsync();
        var refreshed = await RefreshAsync(api, memberRefresh);

        // AC 6
        refreshed.StatusCode.ShouldBe(HttpStatusCode.OK);
        var newAccess = (await refreshed.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("accessToken").GetString()!;
        (await GetTenantAsync(api, newAccess, ownerTenantId)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await MyTenantIdsAsync(api, newAccess)).ShouldHaveSingleItem().ShouldNotBe(ownerTenantId);
    }

    [Theory]
    [InlineData("not-a-token")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]  // well-formed but never issued
    public async Task Unknown_token_is_401(string refreshToken)
    {
        await using var api = await NewApiWithUserAsync();

        var response = await RefreshAsync(api, refreshToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "refreshToken": "" }""")]
    [InlineData("""{ "refreshToken": """)]
    public async Task Missing_token_or_malformed_body_is_400(string json)
    {
        await using var api = new SignUpApiFactory(postgres);

        var response = await api.CreateAnonymousClient().PostAsync("/api/v1/auth/refresh",
            new StringContent(json, new MediaTypeHeaderValue("application/json")), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
    }

    private async Task<SignUpApiFactory> NewApiWithUserAsync()
    {
        var api = new SignUpApiFactory(postgres);
        (await api.SignUpAsync(Email, Password)).StatusCode.ShouldBe(HttpStatusCode.Created);
        return api;
    }

    private static async Task<(string AccessToken, string RefreshToken)> LoginTokensAsync(SignUpApiFactory api, string email = Email)
    {
        var response = await api.CreateAnonymousClient().PostAsJsonAsync("/api/v1/auth/login", new { email, password = Password }, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        return (body.GetProperty("accessToken").GetString()!, body.GetProperty("refreshToken").GetString()!);
    }

    private static Task<HttpResponseMessage> RefreshAsync(SignUpApiFactory api, string refreshToken) =>
        api.CreateAnonymousClient().PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken }, Ct);

    private static async Task<string> RefreshTokenOfAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("refreshToken").GetString()!;
    }

    private static Task<HttpResponseMessage> LogoutAsync(SignUpApiFactory api, string accessToken, string refreshToken) =>
        Bearer(api, accessToken).PostAsJsonAsync("/api/v1/auth/logout", new { refreshToken }, Ct);

    private static Task<HttpResponseMessage> GetTenantAsync(SignUpApiFactory api, string accessToken, Guid tenantId) =>
        Bearer(api, accessToken).GetAsync($"/api/v1/tenants/{tenantId}", Ct);

    private static async Task<List<Guid>> MyTenantIdsAsync(SignUpApiFactory api, string accessToken)
    {
        var tenants = await Bearer(api, accessToken).GetFromJsonAsync<List<JsonElement>>("/api/v1/me/tenants", Ct);
        return [.. tenants!.Select(t => t.GetProperty("id").GetGuid())];
    }

    private static HttpClient Bearer(SignUpApiFactory api, string accessToken)
    {
        var client = api.CreateAnonymousClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }

    /// <summary>Joins a user to a tenant directly in the Tenants schema: invitations (F-006) don't exist yet.</summary>
    private static Task AddMembershipAsync(SignUpApiFactory api, Guid tenantId, Guid userId) =>
        api.WithScopeAsync(sp => sp.GetRequiredService<IdentityModuleDbContext>().Database.ExecuteSqlAsync(
            $"INSERT INTO tenants.memberships (tenant_id, user_id, joined_at) VALUES ({tenantId}, {userId}, {api.Clock.GetUtcNow()})", Ct));

    private static Task<List<RefreshToken>> RefreshTokensAsync(SignUpApiFactory api) =>
        api.WithScopeAsync(sp => sp.GetRequiredService<IdentityModuleDbContext>().RefreshTokens.AsNoTracking().ToListAsync(Ct));
}
