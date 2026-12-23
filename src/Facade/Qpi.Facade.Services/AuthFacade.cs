using Qpi.Facade.Contracts;
using Qpi.Identity.Contracts;
using InvalidCredentialsException = Qpi.Facade.Contracts.InvalidCredentialsException;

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
        catch (Identity.Contracts.InvalidCredentialsException)
        {
            throw new InvalidCredentialsException();
        }
        catch (UserLockedOutException ex)
        {
            throw new AccountLockedException(ex.LockoutEnd);
        }
    }

    public Task LogoutAsync(Guid userId, LogoutRequest request, CancellationToken ct) =>
        auth.LogoutAsync(userId, request.RefreshToken, ct);

    public JsonWebKeySetResponse GetSigningKeys() =>
        new([.. signingKeys.GetPublicKeys().Select(k => new JsonWebKeyResponse(k.Kty, k.Use, k.Alg, k.Kid, k.N, k.E))]);
}
