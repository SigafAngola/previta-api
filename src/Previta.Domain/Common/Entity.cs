namespace Previta.Domain.Common;

/// <summary>
/// Entidade com identidade estável. Os IDs são UUIDv7 gerados na aplicação (ADR-014).
/// </summary>
public abstract class Entity
{
    protected Entity(Guid id)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("O identificador não pode ser vazio.", nameof(id));
        }

        Id = id;
    }

    // Construtor para materialização pelo ORM.
    protected Entity()
    {
    }

    public Guid Id { get; private init; }

    public override bool Equals(object? obj) =>
        obj is Entity other && other.GetType() == GetType() && other.Id == Id;

    public override int GetHashCode() => HashCode.Combine(GetType(), Id);
}
