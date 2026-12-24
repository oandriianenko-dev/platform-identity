namespace Qpi.Facade.Controllers.Authorization;

/// <summary>The route convention for tenant-scoped endpoints.</summary>
public static class TenantRoute
{
    /// <summary>
    /// Only tenant-scoped endpoints use this route parameter name. Platform endpoints that act on a tenant
    /// use <c>{id}</c>, so the membership check doesn't apply to them (F-002).
    /// </summary>
    public const string Parameter = "tenantId";
}
