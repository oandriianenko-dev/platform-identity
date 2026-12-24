using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Qpi.Facade.Contracts;
using Qpi.Facade.Contracts.Exceptions;
using Qpi.Facade.Contracts.Models;
using Qpi.Facade.Contracts.Permissions;
using Qpi.Facade.Controllers.Authorization;

namespace Qpi.Facade.Controllers;

/// <summary>
/// Platform-admin tenant management (F-004). The route parameter is <c>{id}</c>, not <c>{tenantId}</c>,
/// so the membership middleware doesn't apply: platform admins needn't be members (F-002).
/// </summary>
/// <param name="tenants">Tenant use cases.</param>
[ApiController, Route("api/v1/platform/tenants")]
public sealed class PlatformTenantsController(ITenantFacade tenants) : ControllerBase
{
    /// <summary>Create a tenant for an existing user.</summary>
    /// <remarks>Platform admins only. The user named by <c>adminEmail</c> becomes the only member and, a moment later, its <c>quorum:admin</c>.</remarks>
    /// <param name="request">The tenant's name and its first admin.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <response code="201">The tenant was created. <c>Location</c> points to it.</response>
    /// <response code="400">The name breaks the name rules, or no user has <c>adminEmail</c>.</response>
    /// <response code="409">Another tenant already has this name's slug.</response>
    [HttpPost, Consumes("application/json")]
    [HasPlatformPermission(PermissionCodes.PlatformTenantsCreate)]
    [ProducesResponseType<TenantResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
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

    /// <summary>Rename a tenant.</summary>
    /// <remarks>Platform admins only. The slug changes with the name, so old SPA links stop working.</remarks>
    /// <param name="id">The tenant's ID.</param>
    /// <param name="request">The new name.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <response code="200">The renamed tenant, with its new slug.</response>
    /// <response code="400">The name breaks the name rules.</response>
    /// <response code="404">No tenant has this ID.</response>
    /// <response code="409">Another tenant already has this name's slug.</response>
    [HttpPut("{id:guid}"), Consumes("application/json")]
    [HasPlatformPermission(PermissionCodes.PlatformTenantsUpdate)]
    [ProducesResponseType<TenantResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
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

    /// <summary>Delete a tenant with all its memberships.</summary>
    /// <remarks>Platform admins only. Permanent. Users stay, even if this was their only tenant.</remarks>
    /// <param name="id">The tenant's ID.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <response code="204">The tenant was deleted.</response>
    /// <response code="404">No tenant has this ID.</response>
    [HttpDelete("{id:guid}")]
    [HasPlatformPermission(PermissionCodes.PlatformTenantsDelete)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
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
