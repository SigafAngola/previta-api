using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Domain.Common;

namespace Previta.Application.Messaging;

/// <summary>
/// Mediador próprio (ADR-021): resolve o handler do pedido no scope actual e envolve-o nos behaviors
/// registados. Sem reflexão por pedido: o pipeline tipado de cada tipo de pedido é criado uma vez e guardado.
/// </summary>
internal sealed class Mediator(IServiceProvider services) : ISender, IDomainEventPublisher
{
    private static readonly ConcurrentDictionary<Type, object> RequestPipelines = new();
    private static readonly ConcurrentDictionary<Type, DomainEventDispatcher> EventDispatchers = new();

    public Task<UseCaseResult<TResult>> SendAsync<TResult>(IRequest<TResult> request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var pipeline = (RequestPipeline<TResult>)RequestPipelines.GetOrAdd(
            request.GetType(),
            static type => Activator.CreateInstance(typeof(RequestPipeline<,>).MakeGenericType(type, typeof(TResult)))!);

        return pipeline.HandleAsync(request, services, cancellationToken);
    }

    public Task PublishAsync(IDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        var dispatcher = EventDispatchers.GetOrAdd(
            domainEvent.GetType(),
            static type => (DomainEventDispatcher)Activator.CreateInstance(typeof(DomainEventDispatcher<>).MakeGenericType(type))!);

        return dispatcher.DispatchAsync(domainEvent, services, cancellationToken);
    }

    private abstract class RequestPipeline<TResult>
    {
        public abstract Task<UseCaseResult<TResult>> HandleAsync(IRequest<TResult> request, IServiceProvider services, CancellationToken cancellationToken);
    }

    private sealed class RequestPipeline<TRequest, TResult> : RequestPipeline<TResult>
        where TRequest : IRequest<TResult>
    {
        public override Task<UseCaseResult<TResult>> HandleAsync(IRequest<TResult> request, IServiceProvider services, CancellationToken cancellationToken)
        {
            var typed = (TRequest)request;
            var handler = services.GetService<IRequestHandler<TRequest, TResult>>()
                ?? throw new InvalidOperationException($"Não há handler registado para {typeof(TRequest).Name}.");

            Func<Task<UseCaseResult<TResult>>> next = () => handler.HandleAsync(typed, cancellationToken);

            // O primeiro behavior registado fica por fora: compõe-se do último para o primeiro.
            var behaviors = services.GetServices<IPipelineBehavior<TRequest, TResult>>().ToArray();
            for (var i = behaviors.Length - 1; i >= 0; i--)
            {
                var behavior = behaviors[i];
                var inner = next;
                next = () => behavior.HandleAsync(typed, inner, cancellationToken);
            }

            return next();
        }
    }

    private abstract class DomainEventDispatcher
    {
        public abstract Task DispatchAsync(IDomainEvent domainEvent, IServiceProvider services, CancellationToken cancellationToken);
    }

    private sealed class DomainEventDispatcher<TEvent> : DomainEventDispatcher
        where TEvent : IDomainEvent
    {
        public override async Task DispatchAsync(IDomainEvent domainEvent, IServiceProvider services, CancellationToken cancellationToken)
        {
            foreach (var handler in services.GetServices<IDomainEventConsumer<TEvent>>())
            {
                await handler.HandleAsync((TEvent)domainEvent, cancellationToken);
            }
        }
    }
}
