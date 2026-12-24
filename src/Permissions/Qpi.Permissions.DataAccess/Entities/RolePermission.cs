namespace Qpi.Permissions.DataAccess.Entities;

/// <summary>One cell of the matrix. <c>quorum:admin</c> has no rows here.</summary>
public sealed class RolePermission
{
    public Guid RoleId { get; init; }
    public required string PermissionCode { get; init; }
}
