namespace Previta.Domain.Common;

/// <summary>
/// Facto de domínio já ocorrido. Será publicado pela outbox transaccional (ADR-008).
/// </summary>
public interface IDomainEvent
{
    Guid EventId { get; }

    DateTimeOffset OccurredAt { get; }
}
