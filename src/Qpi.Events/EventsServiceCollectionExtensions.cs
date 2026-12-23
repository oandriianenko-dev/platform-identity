using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Qpi.Events.Contracts;

namespace Qpi.Events;

public static class EventsServiceCollectionExtensions
{
    /// <summary>Registers the in-memory publisher and the background dispatcher.</summary>
    public static IServiceCollection AddInMemoryEvents(this IServiceCollection services)
    {
        services.TryAddSingleton<InMemoryEventChannel>();
        services.TryAddSingleton<IEventPublisher>(sp => sp.GetRequiredService<InMemoryEventChannel>());
        services.AddHostedService<EventDispatcher>();
        return services;
    }

    /// <summary>
    /// Registers every <see cref="IDomainEventsHandler"/> in the assembly as a scoped
    /// <see cref="IEventHandler{TEvent}"/> for each event it handles.
    /// </summary>
    public static IServiceCollection AddDomainEventHandlers(this IServiceCollection services, Assembly assembly)
    {
        var handlers = assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IDomainEventsHandler).IsAssignableFrom(t));

        foreach (var handler in handlers)
        foreach (var contract in handler.GetInterfaces()
                     .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEventHandler<>)))
        {
            services.TryAddEnumerable(ServiceDescriptor.Scoped(contract, handler));
        }

        return services;
    }
}
