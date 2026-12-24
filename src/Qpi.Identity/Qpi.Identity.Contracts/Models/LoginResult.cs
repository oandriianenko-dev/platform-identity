namespace Qpi.Identity.Contracts.Models;

/// <summary>The tokens issued by login and by refresh.</summary>
/// <param name="ExpiresIn">Access token lifetime in seconds.</param>
public sealed record LoginResult(string AccessToken, string RefreshToken, int ExpiresIn);
