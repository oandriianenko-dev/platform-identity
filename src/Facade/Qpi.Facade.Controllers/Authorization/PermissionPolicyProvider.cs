using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace Qpi.Facade.Controllers.Authorization;

/// <summary>Builds a policy on the fly for every <c>permission:*</c> and <c>platform-permission:*</c> name.</summary>
/// <param name="options">The app's authorization options, for every other policy.</param>
public sealed class PermissionPolicyProvider(IOptions<AuthorizationOptions> options) : IAuthorizationPolicyProvider
{
    /// <summary>Policy name prefix of <see cref="HasPermissionAttribute"/>.</summary>
    public const string TenantPrefix = "permission:";
    /// <summary>Policy name prefix of <see cref="HasPlatformPermissionAttribute"/>.</summary>
    public const string PlatformPrefix = "platform-permission:";

    private readonly DefaultAuthorizationPolicyProvider _fallback = new(options);

    /// <inheritdoc />
    public Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (policyName.StartsWith(TenantPrefix, StringComparison.Ordinal))
            return Task.FromResult<AuthorizationPolicy?>(Build(new PermissionRequirement(policyName[TenantPrefix.Length..])));

        if (policyName.StartsWith(PlatformPrefix, StringComparison.Ordinal))
            return Task.FromResult<AuthorizationPolicy?>(Build(new PlatformPermissionRequirement(policyName[PlatformPrefix.Length..])));

        return _fallback.GetPolicyAsync(policyName);
    }

    /// <inheritdoc />
    public Task<AuthorizationPolicy> GetDefaultPolicyAsync() => _fallback.GetDefaultPolicyAsync();

    /// <inheritdoc />
    public Task<AuthorizationPolicy?> GetFallbackPolicyAsync() => _fallback.GetFallbackPolicyAsync();

    private static AuthorizationPolicy Build(IAuthorizationRequirement requirement) =>
        new AuthorizationPolicyBuilder().RequireAuthenticatedUser().AddRequirements(requirement).Build();
}

/// <summary>Requires a tenant-wide permission in the route's tenant.</summary>
/// <param name="PermissionCode">The required code.</param>
public sealed record PermissionRequirement(string PermissionCode) : IAuthorizationRequirement;

/// <summary>Requires a platform-wide permission.</summary>
/// <param name="PermissionCode">The required code.</param>
public sealed record PlatformPermissionRequirement(string PermissionCode) : IAuthorizationRequirement;
