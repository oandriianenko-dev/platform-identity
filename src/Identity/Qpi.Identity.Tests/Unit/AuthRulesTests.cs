using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.JsonWebTokens;
using Qpi.Identity.DataAccess.Entities;
using Qpi.Identity.Services.Rules;
using Qpi.Identity.Services.Settings;
using Qpi.Identity.Services.Tokens;
using Qpi.Tests.Common;

namespace Qpi.Identity.Tests.Unit;

/// <summary>F-002 unit tests: claim building, lifetimes, lockout window rules; F-003 token hashing used by login.</summary>
public sealed class AuthRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 9, 0, 0, TimeSpan.Zero);

    private static readonly IOptions<JwtOptions> Jwt = Options.Create(new JwtOptions
    {
        Issuer = "issuer",
        Audience = "audience",
        SigningKeyPem = TestJwt.PrivateKeyPem,
    });

    [Fact]
    public void Access_token_carries_only_sub_iss_aud_exp_iat_and_jti_and_lives_10_minutes()
    {
        var key = new SigningKey(Jwt);
        var userId = Guid.CreateVersion7();

        var token = new JsonWebToken(new AccessTokenIssuer(key, Jwt, new FakeTimeProvider(Now)).Issue(userId));

        token.Claims.Select(c => c.Type).Order().ShouldBe(["aud", "exp", "iat", "iss", "jti", "sub"]);
        token.Subject.ShouldBe(userId.ToString());
        token.Issuer.ShouldBe("issuer");
        token.Audiences.ShouldBe(["audience"]);
        token.IssuedAt.ShouldBe(Now.UtcDateTime);
        token.ValidTo.ShouldBe(Now.AddMinutes(10).UtcDateTime);
        token.Id.ShouldNotBeNullOrEmpty();
        token.Alg.ShouldBe("RS256");
        token.Kid.ShouldBe(key.PublicKey.Kid);
    }

    [Fact]
    public void Each_access_token_has_its_own_jti_and_expires_in_is_600_seconds()
    {
        var issuer = new AccessTokenIssuer(new SigningKey(Jwt), Jwt, new FakeTimeProvider(Now));
        var userId = Guid.CreateVersion7();

        new JsonWebToken(issuer.Issue(userId)).Id.ShouldNotBe(new JsonWebToken(issuer.Issue(userId)).Id);
        issuer.ExpiresInSeconds.ShouldBe(600);
        TokenLifetimes.RefreshToken.ShouldBe(TimeSpan.FromDays(7));
    }

    [Fact]
    public void Kid_is_the_RFC_7638_thumbprint_of_the_public_key()
    {
        var key = new SigningKey(Jwt).PublicKey;

        var canonical = $$"""{"e":"{{key.E}}","kty":"RSA","n":"{{key.N}}"}""";
        var expected = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(canonical))).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        key.Kid.ShouldBe(expected);
        new SigningKey(Jwt).PublicKey.Kid.ShouldBe(key.Kid);  // stable for the same key
    }

    [Fact]
    public void Missing_signing_key_fails_with_a_message_that_names_the_setting()
    {
        var ex = Should.Throw<InvalidOperationException>(() => new SigningKey(Options.Create(new JwtOptions())));
        ex.Message.ShouldContain("Jwt:SigningKeyPem");
    }

    [Fact]
    public void Refresh_token_is_256_random_bits_and_only_its_SHA256_is_kept()
    {
        var (token, hash) = RefreshTokenValues.Generate();

        var bytes = Convert.FromBase64String(token.Replace('-', '+').Replace('_', '/') + "=");
        bytes.Length.ShouldBe(32);
        hash.ShouldBe(Convert.ToHexStringLower(SHA256.HashData(bytes)));
        RefreshTokenValues.TryHash(token).ShouldBe(hash);
        RefreshTokenValues.Generate().Token.ShouldNotBe(token);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not a token")]
    [InlineData("AAAA")]
    [InlineData("!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!")]
    public void Malformed_refresh_token_has_no_hash(string token) =>
        RefreshTokenValues.TryHash(token).ShouldBeNull();

    [Fact]
    public void First_failure_counts_one()
    {
        var user = new User();

        LockoutRules.RecordFailure(user, Now);

        user.AccessFailedCount.ShouldBe(1);
        user.LastFailedAt.ShouldBe(Now);
        user.LockoutEnd.ShouldBeNull();
    }

    [Fact]
    public void Fifth_failure_within_the_window_locks_for_an_hour_and_resets_the_count()
    {
        var user = new User();
        for (var i = 0; i < 4; i++)
            LockoutRules.RecordFailure(user, Now.AddMinutes(50 * i));  // each within an hour of the previous one
        user.AccessFailedCount.ShouldBe(4);
        LockoutRules.IsLockedOut(user, Now.AddMinutes(150)).ShouldBeFalse();

        var fifth = Now.AddMinutes(200);
        LockoutRules.RecordFailure(user, fifth);

        user.LockoutEnd.ShouldBe(fifth.AddHours(1));
        user.AccessFailedCount.ShouldBe(0);
        LockoutRules.IsLockedOut(user, fifth.AddMinutes(59)).ShouldBeTrue();
        LockoutRules.IsLockedOut(user, fifth.AddHours(1)).ShouldBeFalse();
    }

    [Fact]
    public void Failure_more_than_an_hour_after_the_previous_one_restarts_at_one()
    {
        var user = new User();
        for (var i = 0; i < 4; i++)
            LockoutRules.RecordFailure(user, Now.AddMinutes(i));

        LockoutRules.RecordFailure(user, Now.AddMinutes(3).AddHours(1).AddSeconds(1));

        user.AccessFailedCount.ShouldBe(1);
        user.LockoutEnd.ShouldBeNull();
    }

    [Fact]
    public void Failure_exactly_an_hour_after_the_previous_one_still_counts()
    {
        var user = new User();
        LockoutRules.RecordFailure(user, Now);

        LockoutRules.RecordFailure(user, Now.AddHours(1));

        user.AccessFailedCount.ShouldBe(2);
    }

    [Fact]
    public void Failure_after_a_lockout_ended_starts_a_new_count()
    {
        var user = new User();
        for (var i = 0; i < 5; i++)
            LockoutRules.RecordFailure(user, Now.AddMinutes(i));

        LockoutRules.RecordFailure(user, user.LockoutEnd!.Value.AddMinutes(1));

        user.AccessFailedCount.ShouldBe(1);
    }

    [Fact]
    public void Success_resets_the_count_and_the_last_failure()
    {
        var user = new User();
        LockoutRules.RecordFailure(user, Now);
        LockoutRules.RecordFailure(user, Now.AddMinutes(1));

        LockoutRules.RecordSuccess(user);

        user.AccessFailedCount.ShouldBe(0);
        user.LastFailedAt.ShouldBeNull();
    }
}
