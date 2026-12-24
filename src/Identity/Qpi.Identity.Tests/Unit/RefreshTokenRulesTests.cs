using Qpi.Identity.DataAccess.Entities;
using Qpi.Identity.Services.Rules;
using Qpi.Identity.Services.Tokens;

namespace Qpi.Identity.Tests.Unit;

/// <summary>F-003 unit tests: the validity rules (consumed, revoked, expired) and new tokens.</summary>
public sealed class RefreshTokenRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Unused_unrevoked_token_before_its_expiry_is_valid() =>
        RefreshTokenRules.StateOf(Token(), Now.AddDays(7).AddTicks(-1)).ShouldBe(RefreshTokenState.Valid);

    [Fact]
    public void Token_is_expired_from_the_moment_expires_at_is_reached() =>
        RefreshTokenRules.StateOf(Token(), Now.AddDays(7)).ShouldBe(RefreshTokenState.Expired);

    [Fact]
    public void Revoked_token_is_revoked() =>
        RefreshTokenRules.StateOf(Token(revokedAt: Now), Now.AddMinutes(1)).ShouldBe(RefreshTokenState.Revoked);

    [Fact]
    public void Consumed_token_is_consumed() =>
        RefreshTokenRules.StateOf(Token(consumedAt: Now), Now.AddMinutes(1)).ShouldBe(RefreshTokenState.Consumed);

    [Fact]
    public void Consumed_wins_over_revoked_and_expired_so_reuse_is_always_detected() =>
        RefreshTokenRules.StateOf(Token(consumedAt: Now, revokedAt: Now.AddMinutes(1)), Now.AddDays(8))
            .ShouldBe(RefreshTokenState.Consumed);

    [Fact]
    public void Revoked_wins_over_expired() =>
        RefreshTokenRules.StateOf(Token(revokedAt: Now), Now.AddDays(8)).ShouldBe(RefreshTokenState.Revoked);

    [Fact]
    public void Issued_token_belongs_to_the_family_lives_7_days_and_stores_only_the_hash()
    {
        var userId = Guid.CreateVersion7();
        var familyId = Guid.CreateVersion7();

        var (token, entity) = RefreshTokenRules.Issue(userId, familyId, Now);

        entity.Id.Version.ShouldBe(7);
        entity.UserId.ShouldBe(userId);
        entity.FamilyId.ShouldBe(familyId);
        entity.TokenHash.ShouldBe(RefreshTokenValues.TryHash(token));
        entity.CreatedAt.ShouldBe(Now);
        entity.ExpiresAt.ShouldBe(Now.AddDays(7));
        entity.ConsumedAt.ShouldBeNull();
        entity.RevokedAt.ShouldBeNull();
        RefreshTokenRules.StateOf(entity, Now).ShouldBe(RefreshTokenState.Valid);
    }

    private static RefreshToken Token(DateTimeOffset? consumedAt = null, DateTimeOffset? revokedAt = null) => new()
    {
        CreatedAt = Now,
        ExpiresAt = Now.AddDays(7),
        ConsumedAt = consumedAt,
        RevokedAt = revokedAt,
    };
}
