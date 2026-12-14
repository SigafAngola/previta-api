namespace Previta.Domain.Common;

/// <summary>
/// Base dos eventos de domínio: identificador próprio e instante em que o facto ocorreu.
/// Os eventos são registados pelo agregado e publicados pela unidade de trabalho antes de gravar,
/// para que os handlers participem na mesma transacção (a outbox do ADR-008 trata a entrega externa).
/// </summary>
public abstract record DomainEvent : IDomainEvent
{
    public Guid EventId { get; } = Guid.CreateVersion7();

    public DateTimeOffset OccurredAt { get; } = DateTimeOffset.UtcNow;
}
