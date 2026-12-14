using Microsoft.EntityFrameworkCore;
using Npgsql;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Abstractions.Persistence;
using Previta.Domain.Common;

namespace Previta.Infrastructure.Persistence;

/// <summary>
/// Adaptador da unidade de trabalho: publica os eventos de domínio dos agregados alterados e grava tudo numa
/// só transacção (SaveChanges). Os handlers dos eventos correm antes da gravação, por isso as alterações que
/// fizerem entram na mesma transacção; se a gravação falhar, nada fica gravado.
/// </summary>
internal sealed class UnitOfWork(PrevitaDbContext db, IDomainEventPublisher publisher) : IUnitOfWork
{
    // Um handler pode alterar agregados que geram novos eventos; acima deste número há um ciclo.
    private const int MaxDispatchRounds = 10;

    public async Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken)
    {
        await PublishDomainEventsAsync(cancellationToken);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return false;
        }
    }

    private async Task PublishDomainEventsAsync(CancellationToken cancellationToken)
    {
        for (var round = 0; round < MaxDispatchRounds; round++)
        {
            var aggregates = db.ChangeTracker.Entries<AggregateRoot>()
                .Select(e => e.Entity)
                .Where(a => a.DomainEvents.Count > 0)
                .ToList();
            if (aggregates.Count == 0)
            {
                return;
            }

            var events = aggregates.SelectMany(a => a.DomainEvents).ToList();
            aggregates.ForEach(a => a.ClearDomainEvents());
            foreach (var domainEvent in events)
            {
                await publisher.PublishAsync(domainEvent, cancellationToken);
            }
        }

        throw new InvalidOperationException($"Os eventos de domínio continuaram a gerar eventos após {MaxDispatchRounds} rondas.");
    }
}
