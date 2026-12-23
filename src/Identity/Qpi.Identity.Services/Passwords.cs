using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Qpi.Identity.DataAccess;

namespace Qpi.Identity.Services;

/// <summary>The F-001 password policy: length only, no composition rules (NIST SP 800-63B, OWASP).</summary>
internal static class PasswordPolicy
{
    public const int MinLength = 12;
    public const int MaxLength = 128;
    public const int HashIterations = 210_000;

    /// <summary>NFKC, as the spec requires before hashing. <c>null</c> if the text isn't valid Unicode (a lone surrogate).</summary>
    public static string? TryNormalize(string password)
    {
        try
        {
            return password.Normalize(NormalizationForm.FormKC);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    /// <summary>Every rule the password breaks. Length is counted in Unicode code points of the NFKC form.</summary>
    public static IReadOnlyList<IdentityError> Validate(string password)
    {
        if (TryNormalize(password) is not { } normalized)
            return [new IdentityError { Code = "PasswordInvalidUnicode", Description = "Password contains invalid Unicode characters." }];

        var length = normalized.EnumerateRunes().Count();
        if (length < MinLength)
            return [new IdentityError { Code = "PasswordTooShort", Description = $"Password must be at least {MinLength} characters long." }];
        if (length > MaxLength)
            return [new IdentityError { Code = "PasswordTooLong", Description = $"Password must be at most {MaxLength} characters long." }];
        return [];
    }
}

/// <summary>
/// Replaces ASP.NET Core Identity's default validator: same 12-character minimum, plus the 128 maximum,
/// counted in code points so a passphrase in any script is measured fairly.
/// </summary>
internal sealed class PasswordPolicyValidator : IPasswordValidator<User>
{
    public Task<IdentityResult> ValidateAsync(UserManager<User> manager, User user, string? password)
    {
        var errors = PasswordPolicy.Validate(password ?? string.Empty);
        return Task.FromResult(errors.Count == 0 ? IdentityResult.Success : IdentityResult.Failed([.. errors]));
    }
}

/// <summary>
/// PBKDF2-HMAC-SHA512 (<see cref="PasswordHasher{TUser}"/>, 210,000 iterations) over the NFKC form of the password,
/// so visually equal inputs from different keyboards hash the same at sign-up and at login.
/// </summary>
internal sealed class NfkcPasswordHasher(IOptions<PasswordHasherOptions> options) : IPasswordHasher<User>
{
    private readonly PasswordHasher<User> _inner = new(options);

    public string HashPassword(User user, string password) =>
        _inner.HashPassword(user, Normalize(password));

    public PasswordVerificationResult VerifyHashedPassword(User user, string hashedPassword, string providedPassword) =>
        PasswordPolicy.TryNormalize(providedPassword) is { } normalized
            ? _inner.VerifyHashedPassword(user, hashedPassword, normalized)
            : PasswordVerificationResult.Failed;

    private static string Normalize(string password) =>
        PasswordPolicy.TryNormalize(password) ?? throw new ArgumentException("Password is not valid Unicode.", nameof(password));
}
