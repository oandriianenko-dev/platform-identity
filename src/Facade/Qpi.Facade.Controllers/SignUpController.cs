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

[ApiController, Route("api/v1/auth")]
public sealed class SignUpController(IAccountFacade accounts) : ControllerBase
{
    /// <summary>F-001. <c>201 { userId }</c>; the SPA then calls <c>POST /login</c>.</summary>
    [HttpPost("sign-up"), AllowAnonymous, EnableRateLimiting(RateLimitPolicies.SignUp)]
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
