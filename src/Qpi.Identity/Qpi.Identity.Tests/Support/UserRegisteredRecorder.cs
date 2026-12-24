using System.Collections.Concurrent;
using Qpi.Events.Contracts;
using Qpi.Identity.Events.Contracts;

namespace Qpi.Identity.Tests.Support;

/// <summary>Records every <see cref="UserRegistered"/> the API publishes.</summary>
internal sealed class UserRegisteredRecorder : IEventHandler<UserRegistered>
{
    private readonly ConcurrentQueue<UserRegistered> _events = new();

    public IReadOnlyList<UserRegistered> Events => [.. _events];

    public Task HandleAsync(UserRegistered @event, CancellationToken ct)
    {
        _events.Enqueue(@event);
        return Task.CompletedTask;
    }
}
