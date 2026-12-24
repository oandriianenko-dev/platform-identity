namespace Qpi.Permissions.Events.Defaults;

/// <summary>
/// The default roles copied into every new tenant (F-005). <c>quorum:admin</c> has no rows: it holds every tenant-wide code.
/// Codes not (yet) in the catalogue are skipped; the <c>quorum.*</c> codes join these lists when they are specified.
/// </summary>
internal static class DefaultRoles
{
    public static readonly IReadOnlyList<(string Name, string[] Permissions)> Editable =
    [
        ("quorum:editor", ["tenant.members.read"]),
        ("quorum:viewer", ["tenant.members.read"]),
    ];
}
