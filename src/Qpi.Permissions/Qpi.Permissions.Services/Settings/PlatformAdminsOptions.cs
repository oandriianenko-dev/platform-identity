namespace Qpi.Permissions.Services.Settings;

/// <summary>The users who hold <c>platform:admin</c>, from configuration <c>PlatformAdmins:UserIds</c> (F-005).</summary>
internal sealed class PlatformAdminsOptions
{
    public const string Section = "PlatformAdmins";

    public List<Guid> UserIds { get; set; } = [];
}
