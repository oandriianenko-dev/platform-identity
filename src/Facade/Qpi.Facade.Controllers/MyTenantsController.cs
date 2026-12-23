using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Qpi.Facade.Contracts;
using Qpi.Facade.Controllers.Authorization;

namespace Qpi.Facade.Controllers;

/// <summary>The current user's tenants (F-004). Any logged-in user; the SPA maps its slug URLs to IDs with this list.</summary>
[ApiController, Route("api/v1/me/tenants")]
public sealed class MyTenantsController(ITenantFacade tenants) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<TenantResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken ct) =>
        Ok(await tenants.GetMyTenantsAsync(User.GetUserId()!.Value, ct));
}
