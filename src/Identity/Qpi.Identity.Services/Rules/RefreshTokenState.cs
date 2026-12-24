namespace Qpi.Identity.Services.Rules;

/// <summary>What a presented refresh token is worth (F-003 refresh flow, step 2).</summary>
internal enum RefreshTokenState
{
    Valid,

    /// <summary>Already exchanged: presenting it again is reuse, which revokes its family.</summary>
    Consumed,

    Revoked,
    Expired,
}
