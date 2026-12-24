using Qpi.Facade.Contracts;
using Qpi.Facade.Contracts.Exceptions;
using Qpi.Facade.Contracts.Models;
using Qpi.Identity.Contracts;
using Qpi.Identity.Contracts.Exceptions;
using Qpi.Identity.Contracts.Models;
using Qpi.Tenants.Contracts;
using Qpi.Tenants.Contracts.Exceptions;

namespace Qpi.Facade.Services;

internal sealed class AccountFacade(ITenantNameService tenantNames, ISignUpService signUp) : IAccountFacade
{
    public async Task<SignUpResponse> SignUpAsync(SignUpRequest request, CancellationToken ct)
    {
        // The tenant name is checked before the user is created (F-001 AC 6 and 7).
        bool available;
        try
        {
            available = await tenantNames.IsNameAvailableAsync(request.TenantName, ct);
        }
        catch (InvalidTenantNameException ex)
        {
            throw new ValidationFailedException(new Dictionary<string, string[]> { [Fields.TenantName] = [ex.Message] });
        }
        if (!available)
            throw new TenantNameTakenException(request.TenantName);

        try
        {
            var result = await signUp.SignUpAsync(new SignUpParameters(request.Email, request.Password, request.TenantName), ct);
            return new SignUpResponse(result.UserId);
        }
        catch (SignUpValidationException ex)
        {
            var errors = new Dictionary<string, string[]>();
            if (ex.EmailErrors.Count > 0)
                errors[Fields.Email] = [.. ex.EmailErrors];
            if (ex.PasswordErrors.Count > 0)
                errors[Fields.Password] = [.. ex.PasswordErrors];
            throw new ValidationFailedException(errors);
        }
        catch (EmailAlreadyRegisteredException)
        {
            throw new EmailTakenException();
        }
    }

    /// <summary>Request field names, as in the ASP.NET Core model validation errors for the same request.</summary>
    internal static class Fields
    {
        public const string Email = nameof(SignUpRequest.Email);
        public const string Password = nameof(SignUpRequest.Password);
        public const string TenantName = nameof(SignUpRequest.TenantName);
    }
}
