using System.Threading.Channels;
using Qpi.Events.Contracts;

namespace Qpi.Events;

/// <summary>
/// The in-process queue between <see cref="IEventPublisher"/> and <see cref="EventDispatcher"/>.
/// Counts events that are queued or being handled, so tests can wait until everything is processed.
/// </summary>
public sealed class InMemoryEventChannel : IEventPublisher
{
    private readonly Channel<IEvent> _channel = Channel.CreateUnbounded<IEvent>(new UnboundedChannelOptions { SingleReader = true });
    private readonly Lock _gate = new();
    private int _pending;
    private TaskCompletionSource _idle = CompletedIdle();

    internal ChannelReader<IEvent> Reader => _channel.Reader;

    public ValueTask PublishAsync(IEvent @event, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(@event);
        lock (_gate)
        {
            if (_pending++ == 0)
                _idle = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }
        return _channel.Writer.WriteAsync(@event, ct);
    }

    /// <summary>Completes when no event is queued or being handled, including events that handlers publish.</summary>
    public Task WhenIdleAsync(CancellationToken ct = default)
    {
        lock (_gate)
            return _idle.Task.WaitAsync(ct);
    }

    internal void MarkHandled()
    {
        lock (_gate)
        {
            if (--_pending == 0)
                _idle.TrySetResult();
        }
    }

    private static TaskCompletionSource CompletedIdle()
    {
        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        tcs.SetResult();
        return tcs;
    }
}
