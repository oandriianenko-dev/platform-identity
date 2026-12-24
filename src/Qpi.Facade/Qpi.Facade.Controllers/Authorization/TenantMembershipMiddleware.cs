using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Qpi.Facade.Contracts;

namespace Qpi.Facade.Controllers.Authorization;

/// <summary>
/// For endpoints with a <c>{tenantId}</c> route parameter: an authenticated user who isn't a member gets 404,
/// the same as for a tenant that doesn't exist (F-002). Runs after authentication and before authorization.
/// </summary>
internal sealed class TenantMembershipMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        if (context.GetEndpoint() is not RouteEndpoint endpoint
            || endpoint.RoutePattern.GetParameter(TenantRoute.Parameter) is null
            || context.User.GetUserId() is not { } userId)
        {
            // No {tenantId}, or anonymous: authorization decides (401 for anonymous).
            await next(context);
            return;
        }

        if (!Guid.TryParse(context.GetRouteValue(TenantRoute.Parameter)?.ToString(), out var tenantId)
            || !await context.RequestServices.GetRequiredService<ITenantFacade>().IsMemberAsync(userId, tenantId, context.RequestAborted))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        await next(context);
    }
}
