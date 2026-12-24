namespace Qpi.Permissions.Contracts;

/// <summary>The "at least one <c>quorum:admin</c>" rule (F-005), used before removing a member (F-004).</summary>
public interface IAdminGuardService
{
    /// <summary>Whether the user holds <c>quorum:admin</c> in the tenant and no other member does.</summary>
    Task<bool> IsLastAdminAsync(Guid tenantId, Guid userId, CancellationToken ct);
}
