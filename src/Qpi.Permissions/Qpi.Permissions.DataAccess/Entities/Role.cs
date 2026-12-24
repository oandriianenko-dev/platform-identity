namespace Qpi.Permissions.DataAccess.Entities;

/// <summary>A role in one tenant. <see cref="IsSystem"/> is true only for <c>quorum:admin</c> (F-005).</summary>
public sealed class Role
{
    /// <summary>The system role: not editable, implicitly holds every tenant-wide permission.</summary>
    public const string AdminName = "quorum:admin";

    public Guid Id { get; init; }
    public Guid TenantId { get; init; }
    public required string Name { get; set; }
    public bool IsSystem { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; set; }

    public List<RolePermission> Permissions { get; init; } = [];
}
