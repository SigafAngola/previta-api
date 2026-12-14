using Previta.Domain.Common;

namespace Previta.Application.Abstractions.Messaging;

/// <summary>
/// Consome um evento de domínio dentro da mesma unidade de trabalho que o produziu.
/// Efeitos externos (email, integrações) não se fazem aqui: vão pela outbox (ADR-008).
/// </summary>
public interface IDomainEventConsumer<in TEvent>
    where TEvent : IDomainEvent
{
    Task HandleAsync(TEvent domainEvent, CancellationToken cancellationToken);
}

/// <summary>
/// Publica eventos de domínio para os respectivos handlers. Usado pela unidade de trabalho antes de gravar.
/// </summary>
public interface IDomainEventPublisher
{
    Task PublishAsync(IDomainEvent domainEvent, CancellationToken cancellationToken);
}
