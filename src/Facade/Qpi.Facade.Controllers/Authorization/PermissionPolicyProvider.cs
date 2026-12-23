using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace Qpi.Facade.Controllers.Authorization;

/// <summary>Builds a policy on the fly for every <c>permission:*</c> and <c>platform-permission:*</c> name.</summary>
public sealed class PermissionPolicyProvider(IOptions<AuthorizationOptions> options) : IAuthorizationPolicyProvider
{
    public const string TenantPrefix = "permission:";
    public const string PlatformPrefix = "platform-permission:";

    private readonly DefaultAuthorizationPolicyProvider _fallback = new(options);

    public Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (policyName.StartsWith(TenantPrefix, StringComparison.Ordinal))
            return Task.FromResult<AuthorizationPolicy?>(Build(new PermissionRequirement(policyName[TenantPrefix.Length..])));

        if (policyName.StartsWith(PlatformPrefix, StringComparison.Ordinal))
            return Task.FromResult<AuthorizationPolicy?>(Build(new PlatformPermissionRequirement(policyName[PlatformPrefix.Length..])));

        return _fallback.GetPolicyAsync(policyName);
    }

    public Task<AuthorizationPolicy> GetDefaultPolicyAsync() => _fallback.GetDefaultPolicyAsync();

    public Task<AuthorizationPolicy?> GetFallbackPolicyAsync() => _fallback.GetFallbackPolicyAsync();

    private static AuthorizationPolicy Build(IAuthorizationRequirement requirement) =>
        new AuthorizationPolicyBuilder().RequireAuthenticatedUser().AddRequirements(requirement).Build();
}

public sealed record PermissionRequirement(string PermissionCode) : IAuthorizationRequirement;

public sealed record PlatformPermissionRequirement(string PermissionCode) : IAuthorizationRequirement;
