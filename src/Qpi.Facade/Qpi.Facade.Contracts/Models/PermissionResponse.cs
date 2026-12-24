namespace Qpi.Facade.Contracts.Models;

/// <summary>A tenant-wide permission that roles can contain.</summary>
/// <param name="Code">The permission code, for example <c>tenant.members.manage</c>.</param>
/// <param name="Description">What the permission allows, for the role editor.</param>
public sealed record PermissionResponse(string Code, string Description);
