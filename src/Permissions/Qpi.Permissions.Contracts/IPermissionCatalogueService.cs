namespace Qpi.Permissions.Contracts;

public enum CatalogueScope
{
    Tenant,
    Platform,
}

public sealed record CatalogueEntry(string Code, CatalogueScope Scope, string Description);

/// <summary>The permission catalogue (F-005). The module never defines codes itself: the facade passes them at startup (architecture Q20).</summary>
public interface IPermissionCatalogueService
{
    /// <summary>Inserts codes that are new and updates the scope and description of known ones. Codes no longer passed are kept.</summary>
    Task SyncAsync(IReadOnlyCollection<CatalogueEntry> entries, CancellationToken ct);

    /// <summary>Every tenant-wide permission, ordered by code.</summary>
    Task<IReadOnlyList<CatalogueEntry>> GetTenantPermissionsAsync(CancellationToken ct);
}
