namespace Qpi.Facade.Contracts;

/// <summary>The request breaks one or more rules. <see cref="Errors"/> maps each request field to every rule it breaks → 400.</summary>
/// <param name="errors">Request field name → every rule it breaks.</param>
public sealed class ValidationFailedException(IReadOnlyDictionary<string, string[]> errors)
    : Exception("One or more validation errors occurred.")
{
    /// <summary>Request field name (<c>Email</c>, <c>Password</c>, <c>TenantName</c>) → every rule it breaks.</summary>
    public IReadOnlyDictionary<string, string[]> Errors { get; } = errors;
}

/// <summary>An account with this email already exists (letter case ignored) → 409.</summary>
public sealed class EmailTakenException() : Exception("An account with this email already exists.");
