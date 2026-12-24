using Qpi.Identity.Contracts.Models;

namespace Qpi.Identity.Contracts;

/// <summary>Self-service sign-up (F-001).</summary>
public interface ISignUpService
{
    /// <summary>
    /// Creates the user and, after the commit, publishes <c>UserRegistered</c>.
    /// Throws <see cref="SignUpValidationException"/> if the email or password breaks the rules,
    /// and <see cref="EmailAlreadyRegisteredException"/> if an account with this email exists (letter case ignored).
    /// </summary>
    Task<SignUpResult> SignUpAsync(SignUpParameters parameters, CancellationToken ct);
}
