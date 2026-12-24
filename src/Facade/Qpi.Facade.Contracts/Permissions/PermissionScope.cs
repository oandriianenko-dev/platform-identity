namespace Qpi.Facade.Contracts.Permissions;

/// <summary>Where a permission applies.</summary>
public enum PermissionScope
{
    /// <summary>Combined into tenant roles. <c>quorum:admin</c> holds every one.</summary>
    Tenant,

    /// <summary>Held only by <c>platform:admin</c>.</summary>
    Platform,
}
