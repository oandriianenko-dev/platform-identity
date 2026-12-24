using System.Collections.Concurrent;
using Qpi.Events.Contracts;
using Qpi.Tenants.Events.Contracts;

namespace Qpi.Tenants.Tests.Support;

/// <summary>Records the events Tenants publishes.</summary>
public sealed class RecordedEvents : IEventHandler<TenantCreated>, IEventHandler<TenantDeleted>, IEventHandler<MemberRemoved>
{
    private readonly ConcurrentQueue<IEvent> _events = new();

    public IReadOnlyList<T> Of<T>() where T : IEvent => [.. _events.OfType<T>()];

    public Task HandleAsync(TenantCreated @event, CancellationToken ct) => Record(@event);

    public Task HandleAsync(TenantDeleted @event, CancellationToken ct) => Record(@event);

    public Task HandleAsync(MemberRemoved @event, CancellationToken ct) => Record(@event);

    private Task Record(IEvent @event)
    {
        _events.Enqueue(@event);
        return Task.CompletedTask;
    }
}
