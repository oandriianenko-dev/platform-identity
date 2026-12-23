namespace Qpi.Permissions.Contracts;

/// <summary>A member's role and effective permission codes. <see cref="Role"/> is <c>null</c> if the member has no role.</summary>
public sealed record MemberPermissions(string? Role, IReadOnlyList<string> Permissions);

/// <summary>Permission checks against current data, no caching (F-005).</summary>
public interface IPermissionService
{
    /// <summary>Whether the member's role in the tenant grants the tenant-wide permission.</summary>
    Task<bool> HasPermissionAsync(Guid tenantId, Guid userId, string permissionCode, CancellationToken ct);

    /// <summary>Whether the user is a configured <c>platform:admin</c> and the code is a platform-wide permission.</summary>
    Task<bool> HasPlatformPermissionAsync(Guid userId, string permissionCode, CancellationToken ct);

    /// <summary>The member's role and effective permissions: every tenant-wide code for <c>quorum:admin</c>.</summary>
    Task<MemberPermissions> GetMemberPermissionsAsync(Guid tenantId, Guid userId, CancellationToken ct);
}
