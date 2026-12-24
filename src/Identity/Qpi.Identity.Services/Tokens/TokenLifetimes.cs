namespace Qpi.Identity.Services.Tokens;

/// <summary>Token lifetimes (F-002 decision 6).</summary>
internal static class TokenLifetimes
{
    public static readonly TimeSpan AccessToken = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan RefreshToken = TimeSpan.FromDays(7);
}
