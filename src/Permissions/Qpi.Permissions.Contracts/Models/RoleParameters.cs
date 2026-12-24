namespace Qpi.Permissions.Contracts.Models;

public sealed record RoleParameters(string Name, IReadOnlyCollection<string> Permissions);
