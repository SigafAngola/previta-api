namespace Previta.Domain.Common;

/// <summary>
/// Facto de domínio já ocorrido, nomeado no passado (ex.: TenantRegistered). Imutável.
/// </summary>
public interface IDomainEvent
{
    Guid EventId { get; }

    DateTimeOffset OccurredAt { get; }
}
