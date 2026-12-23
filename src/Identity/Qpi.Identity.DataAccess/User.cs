using Microsoft.AspNetCore.Identity;

namespace Qpi.Identity.DataAccess;

/// <summary>A platform user (F-001). Global: not owned by a tenant.</summary>
public sealed class User : IdentityUser<Guid>
{
    public DateTimeOffset CreatedAt { get; set; }
}
