using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Qpi.Identity.DataAccess.Entities;
using Qpi.Identity.Services.Rules;

namespace Qpi.Identity.Services.AspNetIdentity;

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
