using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Qpi.Api.Setup;

/// <summary>
/// Validates access tokens issued by this service (F-002): RS256, issuer, audience, lifetime.
/// The public key is derived from the private key in <c>Jwt:SigningKeyPem</c>
/// (Parameter Store in AWS, <c>appsettings.Local.json</c> locally).
/// </summary>
internal sealed class JwtBearerSetup(IConfiguration configuration, TimeProvider clock)
    : IConfigureNamedOptions<JwtBearerOptions>
{
    public void Configure(string? name, JwtBearerOptions options)
    {
        if (name != JwtBearerDefaults.AuthenticationScheme)
            return;

        var jwt = configuration.GetSection("Jwt");
        var pem = jwt["SigningKeyPem"]
            ?? throw new InvalidOperationException("Jwt:SigningKeyPem is missing. Locally, put a generated RSA key in appsettings.Local.json.");

        var rsa = RSA.Create();
        rsa.ImportFromPem(pem);

        var clockSkew = TimeSpan.FromSeconds(30);

        options.MapInboundClaims = false;  // keep "sub" as "sub"
        options.TimeProvider = clock;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt["Issuer"],
            ValidAudience = jwt["Audience"],
            IssuerSigningKey = new RsaSecurityKey(rsa.ExportParameters(includePrivateParameters: false)),
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ClockSkew = clockSkew,
            // The default lifetime check reads the real clock; this one uses TimeProvider, so tests can move time.
            LifetimeValidator = (notBefore, expires, _, _) =>
            {
                var now = clock.GetUtcNow().UtcDateTime;
                return (notBefore is null || notBefore.Value <= now + clockSkew)
                    && expires is not null && expires.Value > now - clockSkew;
            },
            NameClaimType = "sub",
        };
    }

    public void Configure(JwtBearerOptions options) => Configure(JwtBearerDefaults.AuthenticationScheme, options);
}
