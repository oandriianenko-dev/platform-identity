using Qpi.Facade.Contracts;
using Qpi.Facade.Contracts.Exceptions;
using Qpi.Facade.Contracts.Models;
using Qpi.Identity.Contracts;
using Qpi.Identity.Contracts.Exceptions;
using Qpi.Identity.Contracts.Models;
using InvalidCredentialsException = Qpi.Facade.Contracts.Exceptions.InvalidCredentialsException;
using InvalidRefreshTokenException = Qpi.Facade.Contracts.Exceptions.InvalidRefreshTokenException;

namespace Qpi.Facade.Services;

internal sealed class AuthFacade(IAuthService auth, ISigningKeys signingKeys) : IAuthFacade
{
    public async Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        try
        {
            var result = await auth.LoginAsync(new LoginParameters(request.Email, request.Password), ct);
            return new LoginResponse(result.AccessToken, result.RefreshToken, result.ExpiresIn);
        }
        catch (Identity.Contracts.Exceptions.InvalidCredentialsException)
        {
            throw new InvalidCredentialsException();
        }
        catch (UserLockedOutException ex)
        {
            throw new AccountLockedException(ex.LockoutEnd);
        }
    }

    public async Task<LoginResponse> RefreshAsync(RefreshRequest request, CancellationToken ct)
    {
        try
        {
            var result = await auth.RefreshAsync(request.RefreshToken, ct);
            return new LoginResponse(result.AccessToken, result.RefreshToken, result.ExpiresIn);
        }
        catch (Identity.Contracts.Exceptions.InvalidRefreshTokenException)
        {
            throw new InvalidRefreshTokenException();
        }
    }

    public Task LogoutAsync(Guid userId, LogoutRequest request, CancellationToken ct) =>
        auth.LogoutAsync(userId, request.RefreshToken, ct);

    public JsonWebKeySetResponse GetSigningKeys() =>
        new([.. signingKeys.GetPublicKeys().Select(k => new JsonWebKeyResponse(k.Kty, k.Use, k.Alg, k.Kid, k.N, k.E))]);
}
