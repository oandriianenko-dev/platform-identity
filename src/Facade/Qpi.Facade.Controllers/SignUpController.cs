using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Qpi.Facade.Contracts;

namespace Qpi.Facade.Controllers;

/// <summary>Rate limiter policy names. The host registers the policies (<c>AddRateLimiter</c>).</summary>
public static class RateLimitPolicies
{
    /// <summary>Sign-up, per client IP (F-001: limits account enumeration).</summary>
    public const string SignUp = "sign-up";
}

/// <summary>Self-service sign-up (F-001).</summary>
/// <param name="accounts">Account use cases.</param>
[ApiController, Route("api/v1/auth")]
[Consumes("application/json")]
public sealed class SignUpController(IAccountFacade accounts) : ControllerBase
{
    /// <summary>Sign up with an email, a password and the name of your first tenant.</summary>
    /// <remarks>
    /// Creates the user. Their tenant is created a moment later, and they become its <c>quorum:admin</c>.
    /// Sign-up doesn't log in: call <c>POST /api/v1/auth/login</c> afterwards.
    /// </remarks>
    /// <param name="request">The sign-up form.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <response code="201">The user was created.</response>
    /// <response code="400">The email, password or tenant name breaks a rule. <c>errors</c> lists every broken rule per field.</response>
    /// <response code="409">The email is already registered, or another tenant already has this name's slug.</response>
    [HttpPost("sign-up"), AllowAnonymous, EnableRateLimiting(RateLimitPolicies.SignUp)]
    [ProducesResponseType<SignUpResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<IActionResult> SignUp(SignUpRequest request, CancellationToken ct)
    {
        try
        {
            var response = await accounts.SignUpAsync(request, ct);
            return StatusCode(StatusCodes.Status201Created, response);
        }
        catch (ValidationFailedException ex)
        {
            foreach (var (field, messages) in ex.Errors)
            foreach (var message in messages)
                ModelState.AddModelError(field, message);
            return ValidationProblem(ModelState);
        }
        catch (EmailTakenException ex)
        {
            return Problem(ex.Message, statusCode: StatusCodes.Status409Conflict, title: "Email already registered");
        }
        catch (TenantNameTakenException ex)
        {
            return Problem(ex.Message, statusCode: StatusCodes.Status409Conflict, title: "Tenant name already taken");
        }
    }
}
