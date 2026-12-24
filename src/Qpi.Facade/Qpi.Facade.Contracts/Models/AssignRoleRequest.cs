namespace Qpi.Facade.Contracts.Models;

/// <summary>Gives a member a role. A member has one role; this replaces the previous one.</summary>
/// <param name="RoleId">A role of the same tenant.</param>
public sealed record AssignRoleRequest(Guid RoleId);
