using CpHub.Contracts;
using CpHub.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CpHub.Infrastructure.Shared.Events;

/// <summary>
/// In-process publish/subscribe (spec 3.4, Observer pattern). A module publishes an event; every
/// <see cref="IEventHandler{T}"/> registered in DI for that event type is called, in the caller's scope.
/// A failing handler is logged and skipped so one subscriber can never break the publisher or the others.
/// </summary>
public sealed class InProcessEventBus(IServiceProvider services, ILogger<InProcessEventBus> logger) : IEventBus
{
    public async Task PublishAsync<T>(T @event, CancellationToken ct = default) where T : IDomainEvent
    {
        ArgumentNullException.ThrowIfNull(@event);

        foreach (var handler in services.GetServices<IEventHandler<T>>())
        {
            try
            {
                await handler.HandleAsync(@event, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Event handler {Handler} failed for {Event}", handler.GetType().Name, typeof(T).Name);
            }
        }
    }
}
