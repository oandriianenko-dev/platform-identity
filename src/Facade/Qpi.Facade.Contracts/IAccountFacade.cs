namespace Qpi.Facade.Contracts;

/// <summary>Account use cases: sign-up (F-001).</summary>
public interface IAccountFacade
{
    /// <summary>
    /// Checks the tenant name (F-004), then creates the user (F-001).
    /// Throws <see cref="ValidationFailedException"/>, <see cref="EmailTakenException"/> or <see cref="TenantNameTakenException"/>.
    /// </summary>
    /// <param name="request">The sign-up form.</param>
    /// <param name="ct">Cancels the request.</param>
    Task<SignUpResponse> SignUpAsync(SignUpRequest request, CancellationToken ct);
}

/// <summary>Self-service sign-up. Creates the user now; their first tenant follows a moment later (F-001, F-004).</summary>
/// <param name="Email">The login email. Unique regardless of letter case, at most 254 characters.</param>
/// <param name="Password">12–128 characters, any characters (passphrases welcome), no composition rules. Stored only as a hash.</param>
/// <param name="TenantName">The name of the user's first tenant, 2–64 characters: Latin letters, digits, spaces, hyphens, underscores, dots, ampersands and apostrophes. Must produce a slug no other tenant has.</param>
public sealed record SignUpRequest(string Email, string Password, string TenantName);

/// <summary>The created user. There's no tenant ID yet: the tenant is created asynchronously right after sign-up.</summary>
/// <param name="UserId">The new user's ID (UUIDv7).</param>
public sealed record SignUpResponse(Guid UserId);
