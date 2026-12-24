using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Qpi.Facade.Contracts;
using Qpi.Facade.Contracts.Exceptions;
using Qpi.Facade.Contracts.Models;
using Qpi.Facade.Contracts.Permissions;
using Qpi.Facade.Controllers.Authorization;

namespace Qpi.Facade.Controllers;

/// <summary>
/// Tenant-scoped endpoints (F-004). The membership middleware has already answered 404 for non-members (F-002),
/// so every action here runs for a member of <c>{tenantId}</c>.
/// </summary>
/// <param name="tenants">Tenant use cases.</param>
[ApiController, Route("api/v1/tenants/{tenantId:guid}")]
public sealed class TenantsController(ITenantFacade tenants) : ControllerBase
{
    /// <summary>Get a tenant you belong to.</summary>
    /// <param name="tenantId">The tenant's ID.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <response code="200">The tenant.</response>
    [HttpGet]
    [ProducesResponseType<TenantDetailsResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid tenantId, CancellationToken ct)
    {
        try
        {
            return Ok(await tenants.GetTenantAsync(tenantId, ct));
        }
        catch (TenantNotFoundException ex)
        {
            return Problem(ex.Message, statusCode: StatusCodes.Status404NotFound);
        }
    }

    /// <summary>List the tenant's members with their emails.</summary>
    /// <remarks>Ordered by when they joined.</remarks>
    /// <param name="tenantId">The tenant's ID.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <response code="200">The members.</response>
    [HttpGet("members")]
    [HasPermission(PermissionCodes.TenantMembersRead)]
    [ProducesResponseType<IReadOnlyList<MemberResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListMembers(Guid tenantId, CancellationToken ct) =>
        Ok(await tenants.GetMembersAsync(tenantId, ct));

    /// <summary>Remove a member from the tenant.</summary>
    /// <remarks>
    /// The removed user loses access on their next request. Their user account stays.
    /// Members can't remove themselves, and the tenant's last <c>quorum:admin</c> can't be removed.
    /// </remarks>
    /// <param name="tenantId">The tenant's ID.</param>
    /// <param name="userId">The member to remove.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <response code="204">The member was removed.</response>
    /// <response code="403">You tried to remove yourself, or you lack <c>tenant.members.manage</c>.</response>
    /// <response code="404">You aren't a member of the tenant, or the user isn't.</response>
    /// <response code="409">The user is the tenant's last <c>quorum:admin</c>.</response>
    [HttpDelete("members/{userId:guid}")]
    [HasPermission(PermissionCodes.TenantMembersManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<IActionResult> RemoveMember(Guid tenantId, Guid userId, CancellationToken ct)
    {
        try
        {
            await tenants.RemoveMemberAsync(User.GetUserId()!.Value, tenantId, userId, ct);
            return NoContent();
        }
        catch (CannotRemoveSelfException ex)
        {
            return Problem(ex.Message, statusCode: StatusCodes.Status403Forbidden);
        }
        catch (MemberNotFoundException ex)
        {
            return Problem(ex.Message, statusCode: StatusCodes.Status404NotFound);
        }
        catch (LastTenantAdminException ex)
        {
            return Problem(ex.Message, statusCode: StatusCodes.Status409Conflict);
        }
    }
}
