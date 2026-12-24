using Microsoft.AspNetCore.Authorization;

namespace Qpi.Facade.Controllers.Authorization;

/// <summary>Requires a tenant-wide permission in the route's tenant.</summary>
/// <param name="PermissionCode">The required code.</param>
public sealed record PermissionRequirement(string PermissionCode) : IAuthorizationRequirement;
