namespace Qpi.Facade.Contracts;

/// <summary>Account use cases: sign-up (F-001).</summary>
public interface IAccountFacade
{
    /// <summary>
    /// Checks the tenant name (F-004), then creates the user (F-001).
    /// Throws <see cref="ValidationFailedException"/>, <see cref="EmailTakenException"/> or <see cref="TenantNameTakenException"/>.
    /// </summary>
    Task<SignUpResponse> SignUpAsync(SignUpRequest request, CancellationToken ct);
}

public sealed record SignUpRequest(string Email, string Password, string TenantName);

public sealed record SignUpResponse(Guid UserId);
