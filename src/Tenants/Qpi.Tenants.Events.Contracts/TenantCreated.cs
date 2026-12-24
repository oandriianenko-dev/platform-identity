using Qpi.Events.Contracts;

namespace Qpi.Tenants.Events.Contracts;

/// <summary>Published after a tenant and its first membership are committed (F-004). Permissions creates the tenant's matrix and makes <paramref name="AdminUserId"/> its <c>quorum:admin</c> (F-005).</summary>
public sealed record TenantCreated(Guid TenantId, Guid AdminUserId, DateTimeOffset CreatedAt) : IEvent;
