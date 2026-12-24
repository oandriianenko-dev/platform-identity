namespace Qpi.Identity.Services.Settings;

/// <summary>Configuration section <c>Jwt</c>. The key comes from Parameter Store in AWS and <c>appsettings.Local.json</c> locally (F-002).</summary>
internal sealed class JwtOptions
{
    public const string Section = "Jwt";

    public string? Issuer { get; set; }
    public string? Audience { get; set; }

    /// <summary>The RSA private key (PEM). Never logged or published.</summary>
    public string? SigningKeyPem { get; set; }
}
