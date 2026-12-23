using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Qpi.Facade.Contracts;
using Qpi.Facade.Controllers.Authorization;

namespace Qpi.Facade.Controllers;

/// <summary>
/// Platform-admin tenant management (F-004). The route parameter is <c>{id}</c>, not <c>{tenantId}</c>,
/// so the membership middleware doesn't apply: platform admins needn't be members (F-002).
/// </summary>
[ApiController, Route("api/v1/platform/tenants")]
public sealed class PlatformTenantsController(ITenantFacade tenants) : ControllerBase
{
    [HttpPost]
    [HasPlatformPermission(PermissionCodes.PlatformTenantsCreate)]
    [ProducesResponseType<TenantResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(CreateTenantRequest request, CancellationToken ct)
    {
        try
        {
            var tenant = await tenants.CreateTenantAsync(User.GetUserId()!.Value, request, ct);
            return Created($"/api/v1/tenants/{tenant.Id}", tenant);
        }
        catch (TenantValidationException ex)
        {
            return Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
        catch (TenantNameTakenException ex)
        {
            return Problem(ex.Message, statusCode: StatusCodes.Status409Conflict);
        }
    }

    [HttpPut("{id:guid}")]
    [HasPlatformPermission(PermissionCodes.PlatformTenantsUpdate)]
    [ProducesResponseType<TenantResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Rename(Guid id, RenameTenantRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await tenants.RenameTenantAsync(id, request, ct));
        }
        catch (TenantValidationException ex)
        {
            return Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
        catch (TenantNotFoundException ex)
        {
            return Problem(ex.Message, statusCode: StatusCodes.Status404NotFound);
        }
        catch (TenantNameTakenException ex)
        {
            return Problem(ex.Message, statusCode: StatusCodes.Status409Conflict);
        }
    }

    [HttpDelete("{id:guid}")]
    [HasPlatformPermission(PermissionCodes.PlatformTenantsDelete)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        try
        {
            await tenants.DeleteTenantAsync(id, ct);
            return NoContent();
        }
        catch (TenantNotFoundException ex)
        {
            return Problem(ex.Message, statusCode: StatusCodes.Status404NotFound);
        }
    }
}
