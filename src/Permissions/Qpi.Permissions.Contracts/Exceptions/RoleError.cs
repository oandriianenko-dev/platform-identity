namespace Qpi.Permissions.Contracts.Exceptions;

public enum RoleError
{
    /// <summary>No role with this ID in this tenant.</summary>
    NotFound,

    /// <summary>The request breaks a rule: name length, reserved prefix, unknown or platform-wide code.</summary>
    Invalid,

    NameTaken,

    /// <summary><c>quorum:admin</c> can't be edited, renamed or deleted.</summary>
    SystemRole,

    InUse,

    /// <summary>The change would leave the tenant without a <c>quorum:admin</c>.</summary>
    LastAdmin,
}
