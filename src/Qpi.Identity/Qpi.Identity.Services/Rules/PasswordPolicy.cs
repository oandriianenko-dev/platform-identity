using System.Text;
using Microsoft.AspNetCore.Identity;

namespace Qpi.Identity.Services.Rules;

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
