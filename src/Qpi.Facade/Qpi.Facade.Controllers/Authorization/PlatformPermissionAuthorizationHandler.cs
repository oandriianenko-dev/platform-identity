using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Qpi.Facade.Contracts;

namespace Qpi.Facade.Controllers.Authorization;

/// <summary>Reads <c>sub</c> from the token and asks <see cref="IPermissionFacade"/> about a platform-wide permission.</summary>
/// <param name="permissions">Answers the permission question.</param>
public sealed class PlatformPermissionAuthorizationHandler(IPermissionFacade permissions)
    : AuthorizationHandler<PlatformPermissionRequirement>
{
    /// <inheritdoc />
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PlatformPermissionRequirement requirement)
    {
        if (context.User.GetUserId() is not { } userId)
            return;

        var ct = (context.Resource as HttpContext)?.RequestAborted ?? CancellationToken.None;
        if (await permissions.HasPlatformPermissionAsync(userId, requirement.PermissionCode, ct))
            context.Succeed(requirement);
    }
}
