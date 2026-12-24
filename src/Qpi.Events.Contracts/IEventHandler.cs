namespace Qpi.Events.Contracts;

/// <summary>
/// Handles one event type. Runs in its own DI scope, after the publisher's transaction has committed.
/// Must cope with the same event arriving twice.
/// </summary>
public interface IEventHandler<in TEvent> where TEvent : IEvent
{
    Task HandleAsync(TEvent @event, CancellationToken ct);
}
