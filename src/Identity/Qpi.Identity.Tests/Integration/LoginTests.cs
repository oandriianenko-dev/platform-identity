using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Qpi.Identity.DataAccess;
using Qpi.Identity.DataAccess.Entities;
using Qpi.Identity.Tests.Support;
using Qpi.Tests.Common;

namespace Qpi.Identity.Tests.Integration;

/// <summary>F-002 test plan (login, lockout, JWKS) and logout, against the real API and Postgres.</summary>
public sealed class LoginTests(PostgresFixture postgres)
{
    private const string Email = "user@example.com";
    private const string Password = "correct horse battery";
    private const string WrongPassword = "wrong horse battery";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Login_returns_a_10_minute_access_token_and_a_7_day_refresh_token_stored_only_as_a_hash()
    {
        await using var api = await NewApiWithUserAsync();

        var response = await LoginAsync(api, " USER@Example.com ", Password);

        // AC 1
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        body.EnumerateObject().Select(p => p.Name).ShouldBe(["accessToken", "refreshToken", "expiresIn"]);
        body.GetProperty("expiresIn").GetInt32().ShouldBe(600);
        var accessToken = new JsonWebToken(body.GetProperty("accessToken").GetString());
        (accessToken.ValidTo - accessToken.IssuedAt).ShouldBe(TimeSpan.FromMinutes(10));

        var refreshToken = body.GetProperty("refreshToken").GetString()!;
        var user = (await api.UsersAsync()).Single();
        var stored = (await RefreshTokensAsync(api)).ShouldHaveSingleItem();
        stored.UserId.ShouldBe(user.Id);
        stored.TokenHash.ShouldBe(Sha256Hex(refreshToken));
        stored.TokenHash.ShouldNotContain(refreshToken);
        stored.Id.Version.ShouldBe(7);
        stored.CreatedAt.ShouldBe(api.Clock.GetUtcNow());
        stored.ExpiresAt.ShouldBe(api.Clock.GetUtcNow().AddDays(7));
        stored.ConsumedAt.ShouldBeNull();
        stored.RevokedAt.ShouldBeNull();
    }

    [Fact]
    public async Task Each_login_starts_a_new_refresh_token_family()
    {
        await using var api = await NewApiWithUserAsync();

        (await LoginAsync(api, Email, Password)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await LoginAsync(api, Email, Password)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await RefreshTokensAsync(api)).Select(t => t.FamilyId).Distinct().Count().ShouldBe(2);
    }

    [Fact]
    public async Task Access_token_validates_with_the_published_JWKS_and_identifies_only_the_user()
    {
        await using var api = await NewApiWithUserAsync();
        var token = await LoginTokenAsync(api);
        var userId = (await api.UsersAsync()).Single().Id;

        var jwks = new JsonWebKeySet(await api.CreateAnonymousClient().GetStringAsync("/.well-known/jwks.json", Ct));
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidIssuer = TestJwt.Issuer,
            ValidAudience = TestJwt.Audience,
            IssuerSigningKeys = jwks.GetSigningKeys(),
            TryAllIssuerSigningKeys = false,  // the token's kid must name the published key
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            LifetimeValidator = (_, expires, _, _) => expires > api.Clock.GetUtcNow().UtcDateTime,
        });

        // AC 3, with no call to Identity beyond fetching the keys.
        result.IsValid.ShouldBeTrue(result.Exception?.Message);
        var jwt = (JsonWebToken)result.SecurityToken;
        jwt.Subject.ShouldBe(userId.ToString());
        jwt.Claims.Select(c => c.Type).Order().ShouldBe(["aud", "exp", "iat", "iss", "jti", "sub"]);  // no tenant, roles or permissions
    }

    [Fact]
    public async Task JWKS_is_anonymous_and_publishes_only_the_public_key()
    {
        await using var api = new SignUpApiFactory(postgres);

        var response = await api.CreateAnonymousClient().GetAsync("/.well-known/jwks.json", Ct);

        // AC 10
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var key = (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("keys").EnumerateArray().ShouldHaveSingleItem();
        key.EnumerateObject().Select(p => p.Name).ShouldBe(["kty", "use", "alg", "kid", "n", "e"]);
        key.GetProperty("kty").GetString().ShouldBe("RSA");
        key.GetProperty("use").GetString().ShouldBe("sig");
        key.GetProperty("alg").GetString().ShouldBe("RS256");

        using var rsa = RSA.Create();
        rsa.ImportFromPem(TestJwt.PrivateKeyPem);
        var publicKey = rsa.ExportParameters(includePrivateParameters: false);
        key.GetProperty("n").GetString().ShouldBe(Base64UrlEncoder.Encode(publicKey.Modulus));
        key.GetProperty("e").GetString().ShouldBe(Base64UrlEncoder.Encode(publicKey.Exponent));
    }

    [Fact]
    public async Task Access_token_from_login_is_accepted_by_the_API_until_it_expires()
    {
        await using var api = await NewApiWithUserAsync();
        var client = api.CreateAnonymousClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await LoginTokenAsync(api));

        (await client.GetAsync("/api/v1/me/tenants", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        api.Clock.Advance(TimeSpan.FromMinutes(10) + TimeSpan.FromSeconds(31));  // past exp and the host's 30 s skew
        (await client.GetAsync("/api/v1/me/tenants", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Unknown_email_and_wrong_password_get_the_same_generic_401()
    {
        await using var api = await NewApiWithUserAsync();

        var unknown = await LoginAsync(api, "nobody@example.com", Password);
        var wrong = await LoginAsync(api, Email, WrongPassword);

        // AC 2
        unknown.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        wrong.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        unknown.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        wrong.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        Comparable(await ProblemAsync(unknown)).ShouldBe(Comparable(await ProblemAsync(wrong)));
        (await RefreshTokensAsync(api)).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("""{ "password": "correct horse battery" }""")]
    [InlineData("""{ "email": "user@example.com" }""")]
    [InlineData("""{ "email": "", "password": "" }""")]
    public async Task Missing_email_or_password_is_400(string json)
    {
        await using var api = new SignUpApiFactory(postgres);

        var response = await api.CreateAnonymousClient().PostAsync("/api/v1/auth/login",
            new StringContent(json, new MediaTypeHeaderValue("application/json")), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
    }

    [Fact]
    public async Task Five_failures_within_an_hour_lock_the_account_for_an_hour_even_with_the_right_password()
    {
        await using var api = await NewApiWithUserAsync();
        for (var i = 1; i <= 5; i++)
        {
            (await LoginAsync(api, Email, WrongPassword)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
            if (i < 5)
                api.Clock.Advance(TimeSpan.FromMinutes(20));  // 80 minutes in all, but each within an hour of the previous one
        }
        var lockedAt = api.Clock.GetUtcNow();
        var user = (await api.UsersAsync()).Single();
        user.LockoutEnd.ShouldBe(lockedAt.AddHours(1));
        user.AccessFailedCount.ShouldBe(0);

        // AC 8
        var locked = await LoginAsync(api, Email, Password);
        locked.StatusCode.ShouldBe((HttpStatusCode)423);
        locked.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        (await LoginAsync(api, Email, WrongPassword)).StatusCode.ShouldBe((HttpStatusCode)423);

        api.Clock.Advance(TimeSpan.FromMinutes(59));
        (await LoginAsync(api, Email, Password)).StatusCode.ShouldBe((HttpStatusCode)423);

        api.Clock.Advance(TimeSpan.FromMinutes(1));  // lockout_end reached
        (await LoginAsync(api, Email, Password)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await RefreshTokensAsync(api)).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Failure_more_than_an_hour_after_the_previous_one_restarts_the_count_at_one()
    {
        await using var api = await NewApiWithUserAsync();
        for (var i = 0; i < 4; i++)
            (await LoginAsync(api, Email, WrongPassword)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        api.Clock.Advance(TimeSpan.FromHours(1) + TimeSpan.FromSeconds(1));
        (await LoginAsync(api, Email, WrongPassword)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        // AC 9
        var user = (await api.UsersAsync()).Single();
        user.AccessFailedCount.ShouldBe(1);
        user.LastFailedAt.ShouldBe(api.Clock.GetUtcNow());
        user.LockoutEnd.ShouldBeNull();
        (await LoginAsync(api, Email, Password)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Successful_login_resets_the_count()
    {
        await using var api = await NewApiWithUserAsync();
        for (var i = 0; i < 4; i++)
            await LoginAsync(api, Email, WrongPassword);

        (await LoginAsync(api, Email, Password)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var user = (await api.UsersAsync()).Single();
        user.AccessFailedCount.ShouldBe(0);
        user.LastFailedAt.ShouldBeNull();

        for (var i = 0; i < 4; i++)
            await LoginAsync(api, Email, WrongPassword);
        (await LoginAsync(api, Email, Password)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Unicode_password_logs_in_with_an_equivalent_form()
    {
        await using var api = new SignUpApiFactory(postgres);
        (await api.SignUpAsync(Email, "ｃｏｒｒｅｃｔ ｈｏｒｓｅ")).StatusCode.ShouldBe(HttpStatusCode.Created);

        // NFKC at login, as at sign-up (F-001).
        (await LoginAsync(api, Email, "correct horse")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Logout_revokes_the_presented_refresh_token()
    {
        await using var api = await NewApiWithUserAsync();
        var (accessToken, refreshToken) = await LoginTokensAsync(api);
        api.Clock.Advance(TimeSpan.FromMinutes(1));

        var response = await LogoutAsync(api, accessToken, refreshToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await RefreshTokensAsync(api)).ShouldHaveSingleItem().RevokedAt.ShouldBe(api.Clock.GetUtcNow());
    }

    [Fact]
    public async Task Logout_leaves_other_tokens_of_the_user_and_a_second_logout_keeps_the_first_revocation_time()
    {
        await using var api = await NewApiWithUserAsync();
        var (accessToken, refreshToken) = await LoginTokensAsync(api);
        await LoginTokensAsync(api);  // another session
        (await LogoutAsync(api, accessToken, refreshToken)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var revokedAt = api.Clock.GetUtcNow();
        api.Clock.Advance(TimeSpan.FromMinutes(1));

        (await LogoutAsync(api, accessToken, refreshToken)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await RefreshTokensAsync(api)).Select(t => t.RevokedAt).Order().ShouldBe([null, revokedAt]);
    }

    [Fact]
    public async Task Logout_with_another_users_refresh_token_revokes_nothing()
    {
        await using var api = await NewApiWithUserAsync();
        (await api.SignUpAsync("other@example.com", Password)).StatusCode.ShouldBe(HttpStatusCode.Created);
        var (_, victimRefreshToken) = await LoginTokensAsync(api);
        var (otherAccessToken, _) = await LoginTokensAsync(api, "other@example.com");

        var response = await LogoutAsync(api, otherAccessToken, victimRefreshToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await RefreshTokensAsync(api)).ShouldAllBe(t => t.RevokedAt == null);
    }

    [Theory]
    [InlineData("not-a-token")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public async Task Logout_with_an_unknown_refresh_token_is_204(string refreshToken)
    {
        await using var api = await NewApiWithUserAsync();
        var (accessToken, _) = await LoginTokensAsync(api);

        (await LogoutAsync(api, accessToken, refreshToken)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await RefreshTokensAsync(api)).ShouldAllBe(t => t.RevokedAt == null);
    }

    [Fact]
    public async Task Logout_without_an_access_token_is_401_and_revokes_nothing()
    {
        await using var api = await NewApiWithUserAsync();
        var (_, refreshToken) = await LoginTokensAsync(api);

        var response = await api.CreateAnonymousClient().PostAsJsonAsync("/api/v1/auth/logout", new { refreshToken }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await RefreshTokensAsync(api)).ShouldHaveSingleItem().RevokedAt.ShouldBeNull();
    }

    private async Task<SignUpApiFactory> NewApiWithUserAsync()
    {
        var api = new SignUpApiFactory(postgres);
        (await api.SignUpAsync(Email, Password)).StatusCode.ShouldBe(HttpStatusCode.Created);
        return api;
    }

    private static Task<HttpResponseMessage> LoginAsync(SignUpApiFactory api, string email, string password) =>
        api.CreateAnonymousClient().PostAsJsonAsync("/api/v1/auth/login", new { email, password }, Ct);

    private static async Task<string> LoginTokenAsync(SignUpApiFactory api) => (await LoginTokensAsync(api)).AccessToken;

    private static async Task<(string AccessToken, string RefreshToken)> LoginTokensAsync(SignUpApiFactory api, string email = Email)
    {
        var response = await LoginAsync(api, email, Password);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        return (body.GetProperty("accessToken").GetString()!, body.GetProperty("refreshToken").GetString()!);
    }

    private static Task<HttpResponseMessage> LogoutAsync(SignUpApiFactory api, string accessToken, string refreshToken)
    {
        var client = api.CreateAnonymousClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client.PostAsJsonAsync("/api/v1/auth/logout", new { refreshToken }, Ct);
    }

    private static Task<List<RefreshToken>> RefreshTokensAsync(SignUpApiFactory api) =>
        api.WithScopeAsync(sp => sp.GetRequiredService<IdentityModuleDbContext>().RefreshTokens.AsNoTracking().ToListAsync(Ct));

    private static async Task<JsonElement> ProblemAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(Ct);

    /// <summary>The problem fields, without the per-request <c>traceId</c>.</summary>
    private static string Comparable(JsonElement problem) =>
        string.Join("|", problem.EnumerateObject().Where(p => p.Name != "traceId").Select(p => $"{p.Name}={p.Value}"));

    private static string Sha256Hex(string base64UrlToken) =>
        Convert.ToHexStringLower(SHA256.HashData(Base64UrlEncoder.DecodeBytes(base64UrlToken)));
}
