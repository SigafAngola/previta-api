namespace Previta.Domain.Common;

/// <summary>
/// Raiz de agregado: fronteira de consistência, de concorrência optimista e de eventos de domínio.
/// </summary>
public abstract class AggregateRoot : Entity, IAuditable
{
    private readonly List<IDomainEvent> _domainEvents = [];

    protected AggregateRoot(Guid id)
        : base(id)
    {
    }

    protected AggregateRoot()
    {
    }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Versão para concorrência optimista; incrementada a cada gravação.</summary>
    public long Version { get; private set; }

    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    public void ClearDomainEvents() => _domainEvents.Clear();

    protected void Raise(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);

    void IAuditable.MarkCreated(DateTimeOffset now)
    {
        CreatedAt = now;
        UpdatedAt = now;
        Version = 1;
    }

    void IAuditable.MarkUpdated(DateTimeOffset now)
    {
        UpdatedAt = now;
        Version++;
    }
}
