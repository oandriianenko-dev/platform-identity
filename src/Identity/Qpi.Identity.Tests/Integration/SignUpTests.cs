using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Qpi.Identity.DataAccess;
using Qpi.Identity.DataAccess.Entities;
using Qpi.Identity.Events.Contracts;
using Qpi.Identity.Tests.Support;
using Qpi.Tests.Common;

namespace Qpi.Identity.Tests.Integration;

/// <summary>F-001 acceptance criteria and test plan, against the real API and Postgres.</summary>
public sealed class SignUpTests(PostgresFixture postgres)
{
    private const string Password = "correct horse battery";

    [Fact]
    public async Task Sign_up_returns_201_with_the_user_id_stores_only_a_hash_and_publishes_UserRegistered_once()
    {
        await using var api = new SignUpApiFactory(postgres);

        var response = await api.SignUpAsync("New.User@Example.com", Password, "Tenant Brand One");
        await api.WhenEventsHandledAsync();

        // AC 1
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        response.Headers.Location.ShouldBeNull();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        var userId = body.GetProperty("userId").GetGuid();
        userId.Version.ShouldBe(7);

        var user = (await api.UsersAsync()).ShouldHaveSingleItem();
        user.Id.ShouldBe(userId);
        user.Email.ShouldBe("New.User@Example.com");
        user.NormalizedEmail.ShouldBe("NEW.USER@EXAMPLE.COM");
        user.UserName.ShouldBe("New.User@Example.com");
        user.CreatedAt.ShouldBe(api.Clock.GetUtcNow());
        user.PasswordHash.ShouldNotBeNullOrEmpty();
        user.PasswordHash.ShouldNotContain(Password);
        (await api.WithScopeAsync(sp => sp.GetRequiredService<UserManager<User>>().CheckPasswordAsync(user, Password))).ShouldBeTrue();

        // AC 2
        api.Registered.Events.ShouldHaveSingleItem()
            .ShouldBe(new UserRegistered(userId, "New.User@Example.com", "Tenant Brand One", api.Clock.GetUtcNow()));
    }

    [Fact]
    public async Task Failed_save_publishes_nothing()
    {
        await using var api = new SignUpApiFactory(postgres) { FailSaves = true };

        var response = await api.SignUpAsync("user@example.com");
        await api.WhenEventsHandledAsync();

        // AC 3
        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        api.Registered.Events.ShouldBeEmpty();
        api.FailSaves = false;
        (await api.UsersAsync()).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("USER@EXAMPLE.COM")]
    [InlineData("User@Example.com")]
    [InlineData("  user@example.com ")]
    public async Task Email_already_registered_in_any_letter_case_is_409(string secondEmail)
    {
        await using var api = new SignUpApiFactory(postgres);
        (await api.SignUpAsync("user@example.com")).StatusCode.ShouldBe(HttpStatusCode.Created);

        var response = await api.SignUpAsync(secondEmail);
        await api.WhenEventsHandledAsync();

        // AC 4
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        (await ProblemAsync(response)).GetProperty("title").GetString().ShouldBe("Email already registered");
        (await api.UsersAsync()).ShouldHaveSingleItem();
        api.Registered.Events.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Concurrent_sign_ups_with_the_same_email_create_exactly_one_account()
    {
        await using var api = new SignUpApiFactory(postgres);

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(i =>
            api.SignUpAsync(i % 2 == 0 ? "race@example.com" : "RACE@example.com")));
        await api.WhenEventsHandledAsync();

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).ShouldBe(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).ShouldBe(5);
        (await api.UsersAsync()).ShouldHaveSingleItem();
        api.Registered.Events.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Password_breaking_the_policy_is_400_listing_every_broken_rule()
    {
        await using var api = new SignUpApiFactory(postgres);

        var response = await api.SignUpAsync("not-an-email", "short");

        // AC 5: both the email and the password errors are listed, not just the first.
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        var errors = (await ProblemAsync(response)).GetProperty("errors");
        errors.GetProperty("Password").EnumerateArray().Select(e => e.GetString()).ShouldBe(["Password must be at least 12 characters long."]);
        errors.GetProperty("Email").EnumerateArray().Select(e => e.GetString()).ShouldBe(["Email is not a valid email address."]);
        (await api.UsersAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task Password_longer_than_128_characters_is_400()
    {
        await using var api = new SignUpApiFactory(postgres);

        var response = await api.SignUpAsync("user@example.com", new string('a', 129));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ProblemAsync(response)).GetProperty("errors").GetProperty("Password")[0].GetString()
            .ShouldBe("Password must be at most 128 characters long.");
    }

    [Fact]
    public async Task Email_longer_than_254_characters_is_400()
    {
        await using var api = new SignUpApiFactory(postgres);

        var response = await api.SignUpAsync(new string('a', 243) + "@example.com");  // 255

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ProblemAsync(response)).GetProperty("errors").GetProperty("Email")[0].GetString()
            .ShouldBe("Email must be at most 254 characters long.");
    }

    [Fact]
    public async Task Unicode_password_is_normalised_so_an_equivalent_form_logs_in()
    {
        await using var api = new SignUpApiFactory(postgres);

        (await api.SignUpAsync("user@example.com", "ｃｏｒｒｅｃｔ ｈｏｒｓｅ")).StatusCode.ShouldBe(HttpStatusCode.Created);

        var user = (await api.UsersAsync()).Single();
        (await api.WithScopeAsync(sp => sp.GetRequiredService<UserManager<User>>().CheckPasswordAsync(user, "correct horse"))).ShouldBeTrue();
    }

    [Fact]
    public async Task Missing_tenant_name_is_400_and_creates_no_user()
    {
        await using var api = new SignUpApiFactory(postgres);

        var response = await api.SignUpAsync("user@example.com", tenantName: null);

        // AC 6
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        (await ProblemAsync(response)).GetProperty("errors").TryGetProperty("TenantName", out _).ShouldBeTrue();
        (await api.UsersAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task Invalid_tenant_name_is_400_and_creates_no_user()
    {
        await using var api = new SignUpApiFactory(postgres);
        api.TenantNames.InvalidNames["Моя компанія"] = true;

        var response = await api.SignUpAsync("user@example.com", tenantName: "Моя компанія");
        await api.WhenEventsHandledAsync();

        // AC 6
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ProblemAsync(response)).GetProperty("errors").TryGetProperty("TenantName", out _).ShouldBeTrue();
        (await api.UsersAsync()).ShouldBeEmpty();
        api.Registered.Events.ShouldBeEmpty();
    }

    [Fact]
    public async Task Taken_tenant_name_is_409_and_creates_no_user()
    {
        await using var api = new SignUpApiFactory(postgres);
        api.TenantNames.TakenNames["Acme"] = true;

        var response = await api.SignUpAsync("user@example.com", tenantName: "Acme");
        await api.WhenEventsHandledAsync();

        // AC 7
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        var problem = await ProblemAsync(response);
        problem.GetProperty("title").GetString().ShouldBe("Tenant name already taken");
        problem.GetProperty("detail").GetString().ShouldBe("Tenant name 'Acme' is already taken.");
        (await api.UsersAsync()).ShouldBeEmpty();
        api.Registered.Events.ShouldBeEmpty();
    }

    [Fact]
    public async Task Sign_up_is_rate_limited_per_ip()
    {
        await using var api = new SignUpApiFactory(postgres, signUpPermitLimit: 2);

        (await api.SignUpAsync("a@example.com", "short")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await api.SignUpAsync("b@example.com", "short")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var response = await api.SignUpAsync("c@example.com");

        response.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        (await api.UsersAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task Migrations_create_the_identity_schema_with_a_unique_normalized_email()
    {
        await using var api = new SignUpApiFactory(postgres);

        // AC 8
        var indexes = await api.WithScopeAsync(sp => sp.GetRequiredService<IdentityModuleDbContext>().Database
            .SqlQuery<string>($"SELECT indexdef AS \"Value\" FROM pg_indexes WHERE schemaname = 'identity' AND tablename = 'users'")
            .ToListAsync(TestContext.Current.CancellationToken));

        indexes.ShouldContain(i => i.StartsWith("CREATE UNIQUE INDEX ix_users_normalized_email ON identity.users", StringComparison.Ordinal));
    }

    private static async Task<JsonElement> ProblemAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
}
