using Microsoft.AspNetCore.Identity;

namespace Qpi.Identity.DataAccess.Entities;

/// <summary>A platform user (F-001). Global: not owned by a tenant.</summary>
public sealed class User : IdentityUser<Guid>
{
    /// <summary>The longest valid email address (RFC 5321 path limit), F-001.</summary>
    public const int EmailMaxLength = 254;

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Time of the most recent failed login (F-002 lockout window). Reset on a successful login.</summary>
    public DateTimeOffset? LastFailedAt { get; set; }
}
