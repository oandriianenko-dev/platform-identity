using Microsoft.AspNetCore.Identity;

namespace Qpi.Identity.DataAccess;

/// <summary>A platform user (F-001). Global: not owned by a tenant.</summary>
public sealed class User : IdentityUser<Guid>
{
    /// <summary>The longest valid email address (RFC 5321 path limit), F-001.</summary>
    public const int EmailMaxLength = 254;

    public DateTimeOffset CreatedAt { get; set; }
}
