namespace Qpi.Facade.Contracts.Models;

/// <summary>Renames a tenant (platform admins only). The slug changes too, so old SPA links stop working.</summary>
/// <param name="Name">2–64 characters: Latin letters, digits, spaces, hyphens, underscores, dots, ampersands and apostrophes. Must produce a slug no other tenant has.</param>
public sealed record RenameTenantRequest(string Name);
