using System.Security.Claims;

namespace Qpi.Facade.Controllers.Authorization;

public static class ClaimsPrincipalExtensions
{
    /// <summary>The user ID from the access token's <c>sub</c> claim, or <c>null</c> if not authenticated.</summary>
    public static Guid? GetUserId(this ClaimsPrincipal user) =>
        user.Identity?.IsAuthenticated == true && Guid.TryParse(user.FindFirstValue("sub"), out var id) ? id : null;
}
