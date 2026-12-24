using Qpi.Identity.DataAccess;

namespace Qpi.Identity.Services;

/// <summary>What a presented refresh token is worth (F-003 refresh flow, step 2).</summary>
internal enum RefreshTokenState
{
    Valid,

    /// <summary>Already exchanged: presenting it again is reuse, which revokes its family.</summary>
    Consumed,

    Revoked,
    Expired,
}

/// <summary>
/// F-003 invariant: a token is valid only if <c>consumed_at</c> and <c>revoked_at</c> are empty and <c>expires_at</c>
/// is in the future. Consumed is checked first, because reuse must revoke the family even if the token is also
/// revoked or expired by now.
/// </summary>
internal static class RefreshTokenRules
{
    public static RefreshTokenState StateOf(RefreshToken token, DateTimeOffset now) =>
        token switch
        {
            { ConsumedAt: not null } => RefreshTokenState.Consumed,
            { RevokedAt: not null } => RefreshTokenState.Revoked,
            _ when token.ExpiresAt <= now => RefreshTokenState.Expired,
            _ => RefreshTokenState.Valid,
        };

    /// <summary>A new token for the user, starting at <paramref name="now"/> and expiring 7 days later.</summary>
    public static (string Token, RefreshToken Entity) Issue(Guid userId, Guid familyId, DateTimeOffset now)
    {
        var (token, hash) = RefreshTokenValues.Generate();
        return (token, new RefreshToken
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            TokenHash = hash,
            FamilyId = familyId,
            CreatedAt = now,
            ExpiresAt = now + TokenLifetimes.RefreshToken,
        });
    }
}
