namespace Previta.Domain.Common;

/// <summary>
/// Datas de criação/alteração e versão, preenchidas pela persistência com o relógio da aplicação.
/// </summary>
public interface IAuditable
{
    DateTimeOffset CreatedAt { get; }

    DateTimeOffset UpdatedAt { get; }

    long Version { get; }

    void MarkCreated(DateTimeOffset now);

    void MarkUpdated(DateTimeOffset now);
}
