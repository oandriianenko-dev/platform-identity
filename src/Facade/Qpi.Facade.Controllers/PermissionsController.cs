using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Qpi.Facade.Contracts;
using Qpi.Facade.Contracts.Exceptions;
using Qpi.Facade.Contracts.Models;
using Qpi.Facade.Contracts.Permissions;
using Qpi.Facade.Controllers.Authorization;

namespace Qpi.Facade.Controllers;

/// <summary>The permission matrix of a tenant (F-005). Non-members get 404 from the membership middleware first.</summary>
/// <param name="permissions">Permission and role use cases.</param>
[ApiController, Route("api/v1/tenants/{tenantId:guid}")]
public sealed class PermissionsController(IPermissionFacade permissions) : ControllerBase
{
    /// <summary>Get your role and permissions in the tenant.</summary>
    /// <remarks>
    /// Only membership is required. Quorum services call this on every request with the user's token,
    /// and the SPA uses it to hide actions the user can't take. Always current: nothing is cached.
    /// </remarks>
    /// <param name="tenantId">The tenant's ID.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <response code="200">Your role and permission codes.</response>
    [HttpGet("me/permissions")]
    [ProducesResponseType<MyPermissionsResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<MyPermissionsResponse>> GetMyPermissions(Guid tenantId, CancellationToken ct) =>
        User.GetUserId() is { } userId
            ? await permissions.GetMyPermissionsAsync(userId, tenantId, ct)
            : Unauthorized();

    /// <summary>List the permissions a role can contain.</summary>
    /// <remarks>Tenant-wide permissions only; platform permissions can't be put in tenant roles.</remarks>
    /// <param name="tenantId">The tenant's ID.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <response code="200">The permission catalogue.</response>
    [HttpGet("permissions")]
    [HasPermission(PermissionCodes.TenantRolesRead)]
    [ProducesResponseType<IReadOnlyList<PermissionResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PermissionResponse>>> GetCatalogue(Guid tenantId, CancellationToken ct) =>
        Ok(await permissions.GetPermissionCatalogueAsync(ct));

    /// <summary>List the tenant's roles.</summary>
    /// <param name="tenantId">The tenant's ID.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <response code="200">The roles with their permissions. <c>quorum:admin</c> lists every tenant-wide permission.</response>
    [HttpGet("roles")]
    [HasPermission(PermissionCodes.TenantRolesRead)]
    [ProducesResponseType<IReadOnlyList<RoleResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<RoleResponse>>> GetRoles(Guid tenantId, CancellationToken ct) =>
        Ok(await permissions.GetRolesAsync(tenantId, ct));

    /// <summary>Create a custom role.</summary>
    /// <param name="tenantId">The tenant's ID.</param>
    /// <param name="request">The role's name and permissions.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <response code="201">The role was created.</response>
    /// <response code="400">The name breaks the rules (length, reserved prefix), or a permission code is unknown or platform-wide.</response>
    /// <response code="409">The tenant already has a role with this name.</response>
    [HttpPost("roles"), Consumes("application/json")]
    [HasPermission(PermissionCodes.TenantRolesCreate)]
    [ProducesResponseType<RoleResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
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

    /// <summary>Rename a role and replace its permissions.</summary>
    /// <remarks>Takes effect on the next request of every member with this role. <c>quorum:admin</c> can't be changed.</remarks>
    /// <param name="tenantId">The tenant's ID.</param>
    /// <param name="roleId">The role's ID.</param>
    /// <param name="request">The role's full new name and permissions.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <response code="200">The updated role.</response>
    /// <response code="400">The name breaks the rules, or a permission code is unknown or platform-wide.</response>
    /// <response code="404">You aren't a member of the tenant, or it has no role with this ID.</response>
    /// <response code="409">The role is <c>quorum:admin</c>, or another role has this name.</response>
    [HttpPut("roles/{roleId:guid}"), Consumes("application/json")]
    [HasPermission(PermissionCodes.TenantRolesUpdate)]
    [ProducesResponseType<RoleResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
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

    /// <summary>Delete a custom role.</summary>
    /// <param name="tenantId">The tenant's ID.</param>
    /// <param name="roleId">The role's ID.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <response code="204">The role was deleted.</response>
    /// <response code="404">You aren't a member of the tenant, or it has no role with this ID.</response>
    /// <response code="409">The role is <c>quorum:admin</c>, or members still have it.</response>
    [HttpDelete("roles/{roleId:guid}")]
    [HasPermission(PermissionCodes.TenantRolesDelete)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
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

    /// <summary>Give a member a role, replacing their current one.</summary>
    /// <remarks>Takes effect on the member's next request. The tenant's last <c>quorum:admin</c> can't be given another role.</remarks>
    /// <param name="tenantId">The tenant's ID.</param>
    /// <param name="userId">The member.</param>
    /// <param name="request">The role to give.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <response code="204">The role was assigned.</response>
    /// <response code="404">You aren't a member of the tenant, the user isn't, or the tenant has no role with this ID.</response>
    /// <response code="409">The member is the tenant's last <c>quorum:admin</c>.</response>
    [HttpPut("members/{userId:guid}/role"), Consumes("application/json")]
    [HasPermission(PermissionCodes.TenantMembersManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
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
