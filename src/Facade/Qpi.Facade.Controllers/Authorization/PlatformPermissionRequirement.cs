using Microsoft.AspNetCore.Authorization;

namespace Qpi.Facade.Controllers.Authorization;

/// <summary>Requires a platform-wide permission.</summary>
/// <param name="PermissionCode">The required code.</param>
public sealed record PlatformPermissionRequirement(string PermissionCode) : IAuthorizationRequirement;
