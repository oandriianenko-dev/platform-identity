using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Qpi.Facade.Contracts;

namespace Qpi.Facade.Controllers.Authorization;

/// <summary>Reads <c>sub</c> from the token and <c>{tenantId}</c> from the route, and asks <see cref="IPermissionFacade"/>.</summary>
public sealed class PermissionAuthorizationHandler(IPermissionFacade permissions)
    : AuthorizationHandler<PermissionRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        if (context.Resource is not HttpContext http
            || context.User.GetUserId() is not { } userId
            || !Guid.TryParse(http.GetRouteValue(TenantRoute.Parameter)?.ToString(), out var tenantId))
            return;

        if (await permissions.HasPermissionAsync(userId, tenantId, requirement.PermissionCode, http.RequestAborted))
            context.Succeed(requirement);
    }
}

/// <summary>Reads <c>sub</c> from the token and asks <see cref="IPermissionFacade"/> about a platform-wide permission.</summary>
public sealed class PlatformPermissionAuthorizationHandler(IPermissionFacade permissions)
    : AuthorizationHandler<PlatformPermissionRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PlatformPermissionRequirement requirement)
    {
        if (context.User.GetUserId() is not { } userId)
            return;

        var ct = (context.Resource as HttpContext)?.RequestAborted ?? CancellationToken.None;
        if (await permissions.HasPlatformPermissionAsync(userId, requirement.PermissionCode, ct))
            context.Succeed(requirement);
    }
}
