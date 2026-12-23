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

/// <param name="TenantName">Not stored by Identity; passed on in <c>UserRegistered</c> (F-004 creates the tenant).</param>
public sealed record SignUpParameters(string Email, string Password, string TenantName);

public sealed record SignUpResult(Guid UserId);

/// <summary>The email or password breaks the F-001 rules. Lists every broken rule.</summary>
public sealed class SignUpValidationException(IReadOnlyList<string> emailErrors, IReadOnlyList<string> passwordErrors)
    : Exception("The sign-up request breaks one or more rules.")
{
    public IReadOnlyList<string> EmailErrors { get; } = emailErrors;
    public IReadOnlyList<string> PasswordErrors { get; } = passwordErrors;
}

/// <summary>An account with this email already exists (letter case ignored).</summary>
public sealed class EmailAlreadyRegisteredException() : Exception("An account with this email already exists.");
