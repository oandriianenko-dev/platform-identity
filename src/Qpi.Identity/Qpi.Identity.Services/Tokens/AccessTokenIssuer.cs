using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Qpi.Identity.Services.Settings;

namespace Qpi.Identity.Services.Tokens;

/// <summary>Access tokens (F-002): RS256, claims <c>sub</c>, <c>iss</c>, <c>aud</c>, <c>exp</c>, <c>iat</c>, <c>jti</c> only. No tenant, roles or permissions.</summary>
internal sealed class AccessTokenIssuer(SigningKey key, IOptions<JwtOptions> options, TimeProvider clock)
{
    // Default times would add nbf and read the real clock; iat and exp are set from TimeProvider instead.
    private static readonly JsonWebTokenHandler Handler = new() { SetDefaultTimesOnTokenCreation = false };

    public int ExpiresInSeconds => (int)TokenLifetimes.AccessToken.TotalSeconds;

    public string Issue(Guid userId)
    {
        var now = clock.GetUtcNow();
        return Handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = options.Value.Issuer,
            Audience = options.Value.Audience,
            Claims = new Dictionary<string, object>
            {
                [JwtRegisteredClaimNames.Sub] = userId.ToString(),
                [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString(),
            },
            IssuedAt = now.UtcDateTime,
            Expires = now.Add(TokenLifetimes.AccessToken).UtcDateTime,
            SigningCredentials = key.Credentials,
        });
    }
}
