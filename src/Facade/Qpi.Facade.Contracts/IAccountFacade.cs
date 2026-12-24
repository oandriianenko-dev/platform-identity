using Qpi.Facade.Contracts.Exceptions;
using Qpi.Facade.Contracts.Models;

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
