namespace Qpi.Events.Contracts;

public interface IEventPublisher
{
    /// <summary>Queues the event for its handlers. Call only after the change it describes is committed.</summary>
    ValueTask PublishAsync(IEvent @event, CancellationToken ct = default);
}
