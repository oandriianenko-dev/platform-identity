using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Qpi.Facade.Contracts;
using Qpi.Facade.Contracts.Models;
using Qpi.Facade.Controllers.Authorization;

namespace Qpi.Facade.Controllers;

/// <summary>The current user's tenants (F-004). Any logged-in user; the SPA maps its slug URLs to IDs with this list.</summary>
/// <param name="tenants">Tenant use cases.</param>
[ApiController, Route("api/v1/me/tenants")]
public sealed class MyTenantsController(ITenantFacade tenants) : ControllerBase
{
    /// <summary>List the tenants you belong to.</summary>
    /// <remarks>Ordered by name. Empty if you belong to none; the SPA then shows its own "no tenant" screen.</remarks>
    /// <param name="ct">Cancels the request.</param>
    /// <response code="200">Your tenants, possibly none.</response>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<TenantResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken ct) =>
        Ok(await tenants.GetMyTenantsAsync(User.GetUserId()!.Value, ct));
}
