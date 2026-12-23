using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Qpi.Facade.Contracts;

namespace Qpi.Facade.Controllers.Authorization;

/// <summary>The route convention for tenant-scoped endpoints.</summary>
public static class TenantRoute
{
    /// <summary>
    /// Only tenant-scoped endpoints use this route parameter name. Platform endpoints that act on a tenant
    /// use <c>{id}</c>, so the membership check doesn't apply to them (F-002).
    /// </summary>
    public const string Parameter = "tenantId";
}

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

/// <summary>Adds the tenant membership middleware to the pipeline.</summary>
public static class TenantMembershipMiddlewareExtensions
{
    /// <summary>Add between <c>UseAuthentication()</c> and <c>UseAuthorization()</c>.</summary>
    public static IApplicationBuilder UseTenantMembership(this IApplicationBuilder app) =>
        app.UseMiddleware<TenantMembershipMiddleware>();
}
