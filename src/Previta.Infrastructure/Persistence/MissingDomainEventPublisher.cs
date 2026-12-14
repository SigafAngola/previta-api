using Previta.Application.Abstractions.Messaging;
using Previta.Domain.Common;

namespace Previta.Infrastructure.Persistence;

/// <summary>
/// Reserva para hosts sem Application (o previta-migrator), onde o DI tem de resolver a unidade de trabalho mas
/// nenhum caso de uso corre. Falha alto se for usado: um evento nunca é descartado em silêncio.
/// Nos hosts com <c>AddApplication()</c> o publicador real (o mediador) tem precedência.
/// </summary>
internal sealed class MissingDomainEventPublisher : IDomainEventPublisher
{
    public Task PublishAsync(IDomainEvent domainEvent, CancellationToken cancellationToken) =>
        throw new InvalidOperationException(
            $"Evento {domainEvent?.GetType().Name} sem publicador: este host não chamou AddApplication().");
}
