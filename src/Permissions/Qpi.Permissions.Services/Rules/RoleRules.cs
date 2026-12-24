using Qpi.Permissions.Contracts.Exceptions;

namespace Qpi.Permissions.Services.Rules;

/// <summary>The F-005 rules that need no database: role names and effective permissions.</summary>
internal static class RoleRules
{
    public const int MinNameLength = 2;
    public const int MaxNameLength = 64;

    /// <summary>Default roles use <c>quorum:</c>, the platform role uses <c>platform:</c>; custom roles may use neither.</summary>
    public static readonly string[] ReservedPrefixes = ["quorum:", "platform:"];

    /// <summary>
    /// The trimmed name for a role being created or updated. Throws <see cref="RoleOperationException"/> (<see cref="RoleError.Invalid"/>)
    /// if it breaks a rule. A default role (<c>quorum:editor</c>) may keep its <paramref name="currentName"/>, but no role may take a new reserved name.
    /// </summary>
    public static string NormalizeCustomName(string? name, string? currentName = null)
    {
        var trimmed = name?.Trim() ?? "";
        if (trimmed == currentName)
            return trimmed;

        if (trimmed.Length is < MinNameLength or > MaxNameLength)
            throw new RoleOperationException(RoleError.Invalid, $"A role name must be {MinNameLength}–{MaxNameLength} characters long.");

        if (ReservedPrefixes.FirstOrDefault(p => trimmed.StartsWith(p, StringComparison.OrdinalIgnoreCase)) is { } prefix)
            throw new RoleOperationException(RoleError.Invalid, $"Role names starting with '{prefix}' are reserved.");

        return trimmed;
    }

    /// <summary>
    /// The codes a role grants: its own rows, or every tenant-wide code for the system role (<c>quorum:admin</c>),
    /// so the system role gets codes added in later releases without any change to the tenant.
    /// </summary>
    public static IReadOnlyList<string> EffectivePermissions(bool isSystem, IEnumerable<string> roleCodes, IEnumerable<string> tenantCatalogue) =>
        (isSystem ? tenantCatalogue : roleCodes).Distinct().Order(StringComparer.Ordinal).ToList();
}
