using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Qpi.Facade.Contracts;
using Qpi.Facade.Controllers.Authorization;

namespace Qpi.Facade.Controllers;

/// <summary>The permission matrix of a tenant (F-005). Non-members get 404 from the membership middleware first.</summary>
[ApiController, Route("api/v1/tenants/{tenantId:guid}")]
public sealed class PermissionsController(IPermissionFacade permissions) : ControllerBase
{
    /// <summary>Only membership is required: Quorum services and the SPA ask what the user may do.</summary>
    [HttpGet("me/permissions")]
    public async Task<ActionResult<MyPermissionsResponse>> GetMyPermissions(Guid tenantId, CancellationToken ct) =>
        User.GetUserId() is { } userId
            ? await permissions.GetMyPermissionsAsync(userId, tenantId, ct)
            : Unauthorized();

    [HttpGet("permissions")]
    [HasPermission(PermissionCodes.TenantRolesRead)]
    public async Task<ActionResult<IReadOnlyList<PermissionResponse>>> GetCatalogue(Guid tenantId, CancellationToken ct) =>
        Ok(await permissions.GetPermissionCatalogueAsync(ct));

    [HttpGet("roles")]
    [HasPermission(PermissionCodes.TenantRolesRead)]
    public async Task<ActionResult<IReadOnlyList<RoleResponse>>> GetRoles(Guid tenantId, CancellationToken ct) =>
        Ok(await permissions.GetRolesAsync(tenantId, ct));

    [HttpPost("roles")]
    [HasPermission(PermissionCodes.TenantRolesCreate)]
    public async Task<IActionResult> CreateRole(Guid tenantId, RoleRequest request, CancellationToken ct)
    {
        try
        {
            var role = await permissions.CreateRoleAsync(tenantId, request, ct);
            return StatusCode(StatusCodes.Status201Created, role);
        }
        catch (Exception ex) when (ToProblem(ex) is { } problem)
        {
            return problem;
        }
    }

    [HttpPut("roles/{roleId:guid}")]
    [HasPermission(PermissionCodes.TenantRolesUpdate)]
    public async Task<IActionResult> UpdateRole(Guid tenantId, Guid roleId, RoleRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await permissions.UpdateRoleAsync(tenantId, roleId, request, ct));
        }
        catch (Exception ex) when (ToProblem(ex) is { } problem)
        {
            return problem;
        }
    }

    [HttpDelete("roles/{roleId:guid}")]
    [HasPermission(PermissionCodes.TenantRolesDelete)]
    public async Task<IActionResult> DeleteRole(Guid tenantId, Guid roleId, CancellationToken ct)
    {
        try
        {
            await permissions.DeleteRoleAsync(tenantId, roleId, ct);
            return NoContent();
        }
        catch (Exception ex) when (ToProblem(ex) is { } problem)
        {
            return problem;
        }
    }

    [HttpPut("members/{userId:guid}/role")]
    [HasPermission(PermissionCodes.TenantMembersManage)]
    public async Task<IActionResult> AssignRole(Guid tenantId, Guid userId, AssignRoleRequest request, CancellationToken ct)
    {
        try
        {
            await permissions.AssignRoleAsync(tenantId, userId, request, ct);
            return NoContent();
        }
        catch (Exception ex) when (ToProblem(ex) is { } problem)
        {
            return problem;
        }
    }

    private ObjectResult? ToProblem(Exception ex) => ex switch
    {
        InvalidRoleException => Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest),
        RoleNotFoundException or RoleAssigneeNotFoundException => Problem(ex.Message, statusCode: StatusCodes.Status404NotFound),
        RoleConflictException => Problem(ex.Message, statusCode: StatusCodes.Status409Conflict),
        _ => null,
    };
}
