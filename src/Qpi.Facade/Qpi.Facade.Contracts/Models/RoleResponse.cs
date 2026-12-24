namespace Qpi.Facade.Contracts.Models;

/// <summary>A role in the tenant's permission matrix.</summary>
/// <param name="Id">The role's ID.</param>
/// <param name="Name">Unique within the tenant. Default roles use the <c>quorum:</c> prefix.</param>
/// <param name="IsSystem"><c>true</c> only for <c>quorum:admin</c>, which can't be edited or deleted and always has every tenant-wide permission.</param>
/// <param name="Permissions">The tenant-wide permission codes the role grants.</param>
public sealed record RoleResponse(Guid Id, string Name, bool IsSystem, IReadOnlyList<string> Permissions);
