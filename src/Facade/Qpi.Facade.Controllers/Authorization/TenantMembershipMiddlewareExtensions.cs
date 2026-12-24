using Microsoft.AspNetCore.Builder;

namespace Qpi.Facade.Controllers.Authorization;

/// <summary>Adds the tenant membership middleware to the pipeline.</summary>
public static class TenantMembershipMiddlewareExtensions
{
    /// <summary>Add between <c>UseAuthentication()</c> and <c>UseAuthorization()</c>.</summary>
    public static IApplicationBuilder UseTenantMembership(this IApplicationBuilder app) =>
        app.UseMiddleware<TenantMembershipMiddleware>();
}
