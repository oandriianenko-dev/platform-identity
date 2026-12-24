using Qpi.Events.Contracts;

namespace Qpi.Tenants.Events.Contracts;

/// <summary>Published after a membership is deleted (F-004).</summary>
public sealed record MemberRemoved(Guid TenantId, Guid UserId, DateTimeOffset RemovedAt) : IEvent;
