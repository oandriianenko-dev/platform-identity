namespace Qpi.Identity.DataAccess.Entities;

/// <summary>
/// A refresh token (F-003 domain model). Only the SHA-256 hash of the raw token is stored.
/// Valid only while <see cref="ConsumedAt"/> and <see cref="RevokedAt"/> are empty and <see cref="ExpiresAt"/> is in the future.
/// </summary>
public sealed class RefreshToken
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    /// <summary>Lower-case hex SHA-256 of the token's 256 random bits.</summary>
    public string TokenHash { get; set; } = string.Empty;

    /// <summary>The rotation chain that started at one login (reuse detection, F-003).</summary>
    public Guid FamilyId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary><c>CreatedAt + 7 days</c>.</summary>
    public DateTimeOffset ExpiresAt { get; set; }

    /// <summary>Set when the token is exchanged for a new one (F-003).</summary>
    public DateTimeOffset? ConsumedAt { get; set; }

    /// <summary>Set on logout (F-002) or reuse detection (F-003).</summary>
    public DateTimeOffset? RevokedAt { get; set; }
}
