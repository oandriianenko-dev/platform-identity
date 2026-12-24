namespace Qpi.Tenants.DataAccess.Entities;

/// <summary>A user's membership in a tenant (F-004, <c>tenants.memberships</c>). Roles live in the Permissions module (F-005).</summary>
public sealed class Membership
{
    public Guid TenantId { get; private set; }

    /// <summary>References the user by ID only: no cross-module foreign key.</summary>
    public Guid UserId { get; private set; }

    public DateTimeOffset JoinedAt { get; private set; }

    private Membership()
    {
    }

    public static Membership Create(Guid tenantId, Guid userId, DateTimeOffset now) =>
        new() { TenantId = tenantId, UserId = userId, JoinedAt = now };
}
