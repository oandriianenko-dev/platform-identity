using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Qpi.Facade.Contracts;
using Qpi.Facade.Controllers.Authorization;

namespace Qpi.Facade.Controllers;

/// <summary>
/// Tenant-scoped endpoints (F-004). The membership middleware has already answered 404 for non-members (F-002),
/// so every action here runs for a member of <c>{tenantId}</c>.
/// </summary>
[ApiController, Route("api/v1/tenants/{tenantId:guid}")]
public sealed class TenantsController(ITenantFacade tenants) : ControllerBase
{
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

    [HttpGet("members")]
    [HasPermission(PermissionCodes.TenantMembersRead)]
    [ProducesResponseType<IReadOnlyList<MemberResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListMembers(Guid tenantId, CancellationToken ct) =>
        Ok(await tenants.GetMembersAsync(tenantId, ct));

    [HttpDelete("members/{userId:guid}")]
    [HasPermission(PermissionCodes.TenantMembersManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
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
