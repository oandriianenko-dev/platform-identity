namespace Qpi.Events.Contracts;

/// <summary>An in-process event. Published after the change it describes is committed.</summary>
public interface IEvent;

/// <summary>Marker: a module's <c>.DI</c> registers every class that implements it.</summary>
public interface IDomainEventsHandler;

/// <summary>
/// Handles one event type. Runs in its own DI scope, after the publisher's transaction has committed.
/// Must cope with the same event arriving twice.
/// </summary>
public interface IEventHandler<in TEvent> where TEvent : IEvent
{
    Task HandleAsync(TEvent @event, CancellationToken ct);
}

public interface IEventPublisher
{
    /// <summary>Queues the event for its handlers. Call only after the change it describes is committed.</summary>
    ValueTask PublishAsync(IEvent @event, CancellationToken ct = default);
}
