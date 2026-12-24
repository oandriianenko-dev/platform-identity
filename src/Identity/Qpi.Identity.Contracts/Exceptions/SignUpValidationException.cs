namespace Qpi.Identity.Contracts.Exceptions;

/// <summary>The email or password breaks the F-001 rules. Lists every broken rule.</summary>
public sealed class SignUpValidationException(IReadOnlyList<string> emailErrors, IReadOnlyList<string> passwordErrors)
    : Exception("The sign-up request breaks one or more rules.")
{
    public IReadOnlyList<string> EmailErrors { get; } = emailErrors;
    public IReadOnlyList<string> PasswordErrors { get; } = passwordErrors;
}
