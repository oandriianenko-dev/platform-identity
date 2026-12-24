namespace Qpi.Facade.Contracts.Models;

/// <summary>The tokens issued by login and by refresh.</summary>
/// <param name="AccessToken">RS256-signed JWT identifying only the user (<c>sub</c>), valid 10 minutes.</param>
/// <param name="RefreshToken">Opaque token, valid 7 days and usable once, for <c>POST /api/v1/auth/refresh</c> and logout.</param>
/// <param name="ExpiresIn">Lifetime of the access token in seconds.</param>
public sealed record LoginResponse(string AccessToken, string RefreshToken, int ExpiresIn);
