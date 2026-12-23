using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Qpi.Facade.Contracts;
using Qpi.Facade.Controllers.Authorization;

namespace Qpi.Facade.Controllers;

/// <summary>Login and logout (F-002). Refreshing tokens is F-003.</summary>
/// <param name="auth">Authentication use cases.</param>
[ApiController, Route("api/v1/auth")]
[Consumes("application/json")]
public sealed class AuthController(IAuthFacade auth) : ControllerBase
{
    /// <summary>Log in with email and password.</summary>
    /// <remarks>
    /// Returns an access token (10 minutes) and a refresh token (7 days). An unknown email and a wrong password get the
    /// same <c>401</c>. Five failed attempts, each within an hour of the previous one, lock the account for an hour:
    /// login then answers <c>423</c>, even with the right password.
    /// </remarks>
    /// <param name="request">The email and password.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <response code="200">Logged in: the tokens.</response>
    /// <response code="400">The email or password is missing. <c>errors</c> lists the missing fields.</response>
    /// <response code="401">Unknown email or wrong password (the same answer for both).</response>
    /// <response code="423">The account is locked for an hour after five failed logins.</response>
    [HttpPost("login"), AllowAnonymous]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status423Locked, "application/problem+json")]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await auth.LoginAsync(request, ct));
        }
        catch (InvalidCredentialsException ex)
        {
            return Problem(ex.Message, statusCode: StatusCodes.Status401Unauthorized, title: "Invalid credentials");
        }
        catch (AccountLockedException ex)
        {
            return Problem(ex.Message, statusCode: StatusCodes.Status423Locked, title: "Account locked");
        }
    }

    /// <summary>Log out by revoking a refresh token.</summary>
    /// <remarks>
    /// Revokes the presented refresh token if it belongs to you; an unknown or someone else's token is ignored.
    /// The access token stays valid until it expires (at most 10 minutes).
    /// </remarks>
    /// <param name="request">The refresh token to revoke.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <response code="204">Logged out.</response>
    /// <response code="400">The refresh token is missing. <c>errors</c> lists the missing field.</response>
    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<IActionResult> Logout(LogoutRequest request, CancellationToken ct)
    {
        await auth.LogoutAsync(User.GetUserId()!.Value, request, ct);
        return NoContent();
    }
}
