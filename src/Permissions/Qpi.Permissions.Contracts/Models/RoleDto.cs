namespace Qpi.Permissions.Contracts.Models;

/// <summary>A tenant role. <see cref="Permissions"/> holds the effective codes: every tenant-wide code for the system role.</summary>
public sealed record RoleDto(Guid Id, string Name, bool IsSystem, IReadOnlyList<string> Permissions);
