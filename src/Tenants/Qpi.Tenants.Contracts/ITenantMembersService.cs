namespace Qpi.Tenants.Contracts;

/// <summary>A tenant's members (F-004). Membership checks are in <see cref="IMembershipService"/>.</summary>
public interface ITenantMembersService
{
    /// <summary>The tenant's members, oldest first. Empty if the tenant doesn't exist.</summary>
    Task<IReadOnlyList<MemberDto>> ListAsync(Guid tenantId, CancellationToken ct);

    /// <summary>Deletes the membership, then publishes <c>MemberRemoved</c>. <c>false</c> if the user isn't a member.</summary>
    Task<bool> RemoveAsync(Guid tenantId, Guid userId, CancellationToken ct);
}

public sealed record MemberDto(Guid UserId, DateTimeOffset JoinedAt);
