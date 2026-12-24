using Qpi.Events.Contracts;

namespace Qpi.Tenants.Events.Contracts;

/// <summary>Published after a tenant and its memberships are deleted (F-004).</summary>
public sealed record TenantDeleted(Guid TenantId, DateTimeOffset DeletedAt) : IEvent;
