namespace Qpi.Facade.Contracts.Models;

/// <summary>Self-service sign-up. Creates the user now; their first tenant follows a moment later (F-001, F-004).</summary>
/// <param name="Email">The login email. Unique regardless of letter case, at most 254 characters.</param>
/// <param name="Password">12–128 characters, any characters (passphrases welcome), no composition rules. Stored only as a hash.</param>
/// <param name="TenantName">The name of the user's first tenant, 2–64 characters: Latin letters, digits, spaces, hyphens, underscores, dots, ampersands and apostrophes. Must produce a slug no other tenant has.</param>
public sealed record SignUpRequest(string Email, string Password, string TenantName);
