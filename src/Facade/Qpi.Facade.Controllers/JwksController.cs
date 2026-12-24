using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Qpi.Facade.Contracts;
using Qpi.Facade.Contracts.Models;

namespace Qpi.Facade.Controllers;

/// <summary>The public keys other services check access tokens with (F-002).</summary>
/// <param name="auth">Authentication use cases.</param>
[ApiController]
public sealed class JwksController(IAuthFacade auth) : ControllerBase
{
    /// <summary>Get the public keys that access tokens are signed with (JWKS).</summary>
    /// <remarks>
    /// A JSON Web Key Set (RFC 7517). Each key's <c>kid</c> matches the <c>kid</c> header of the tokens it signed,
    /// so other services can check signature, issuer, audience and expiry without calling this service again.
    /// </remarks>
    /// <response code="200">The key set. Only public keys.</response>
    [HttpGet("/.well-known/jwks.json"), AllowAnonymous]
    [ProducesResponseType<JsonWebKeySetResponse>(StatusCodes.Status200OK)]
    public ActionResult<JsonWebKeySetResponse> Get() => auth.GetSigningKeys();
}
