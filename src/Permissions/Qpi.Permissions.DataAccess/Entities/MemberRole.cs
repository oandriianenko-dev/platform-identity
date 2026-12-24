namespace Qpi.Permissions.DataAccess.Entities;

/// <summary>A member's role in a tenant. One role per member: the key is (<see cref="TenantId"/>, <see cref="UserId"/>).</summary>
public sealed class MemberRole
{
    public Guid TenantId { get; init; }
    public Guid UserId { get; init; }
    public Guid RoleId { get; set; }

    public Role? Role { get; init; }
}
