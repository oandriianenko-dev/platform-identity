using System.Reflection;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Qpi.Events.Contracts;

namespace Qpi.Events;

/// <summary>
/// Reads events from <see cref="InMemoryEventChannel"/> and runs every registered handler,
/// each in its own DI scope (so with its own DbContext and transaction).
/// Delivery is at most once: an event is lost if the process stops before its handlers finish.
/// </summary>
internal sealed class EventDispatcher(
    InMemoryEventChannel channel,
    IServiceScopeFactory scopes,
    ILogger<EventDispatcher> logger) : BackgroundService
{
    private static readonly TimeSpan[] RetryDelays =
        [TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(500), TimeSpan.FromSeconds(1)];

    private static readonly MethodInfo InvokeMethod =
        typeof(EventDispatcher).GetMethod(nameof(Invoke), BindingFlags.NonPublic | BindingFlags.Static)!;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var @event in channel.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await DispatchAsync(@event, stoppingToken);
            }
            finally
            {
                channel.MarkHandled();
            }
        }
    }

    private async Task DispatchAsync(IEvent @event, CancellationToken ct)
    {
        var handlerType = typeof(IEventHandler<>).MakeGenericType(@event.GetType());

        int handlerCount;
        using (var probe = scopes.CreateScope())
            handlerCount = probe.ServiceProvider.GetServices(handlerType).Count();

        // Each handler runs and retries on its own, so one failing handler doesn't stop the others.
        for (var i = 0; i < handlerCount; i++)
            await RunWithRetriesAsync(@event, handlerType, i, ct);
    }

    private async Task RunWithRetriesAsync(IEvent @event, Type handlerType, int index, CancellationToken ct)
    {
        var invoke = InvokeMethod.MakeGenericMethod(@event.GetType());

        for (var attempt = 0; ; attempt++)
        {
            var handlerName = handlerType.Name;
            try
            {
                using var scope = scopes.CreateScope();
                var handler = scope.ServiceProvider.GetServices(handlerType).ElementAt(index)!;
                handlerName = handler.GetType().Name;
                await (Task)invoke.Invoke(null, [handler, @event, ct])!;
                return;
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                if (attempt < RetryDelays.Length)
                {
                    logger.LogWarning(ex, "Handler {Handler} failed for {Event} (attempt {Attempt}), retrying",
                        handlerName, @event.GetType().Name, attempt + 1);
                    await Task.Delay(RetryDelays[attempt], ct);
                    continue;
                }

                logger.LogError(ex, "Handler {Handler} gave up on {Event}: {Payload}",
                    handlerName, @event.GetType().Name, JsonSerializer.Serialize(@event, @event.GetType()));
                return;
            }
        }
    }

    private static Task Invoke<TEvent>(object handler, IEvent @event, CancellationToken ct) where TEvent : IEvent =>
        ((IEventHandler<TEvent>)handler).HandleAsync((TEvent)@event, ct);
}
