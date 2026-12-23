using Qpi.Events.Contracts;

namespace Qpi.Identity.Events.Contracts;

/// <summary>Published after a new user is committed (F-001). Tenants creates the user's first tenant from it (F-004).</summary>
public sealed record UserRegistered(Guid UserId, string Email, string TenantName, DateTimeOffset RegisteredAt) : IEvent;
