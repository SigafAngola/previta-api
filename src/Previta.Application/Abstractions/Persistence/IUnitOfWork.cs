namespace Previta.Application.Abstractions.Persistence;

/// <summary>
/// Porta de persistência transaccional: grava todas as alterações de um caso de uso numa só transacção.
/// </summary>
public interface IUnitOfWork
{
    /// <summary>
    /// Grava as alterações. Devolve <c>false</c> se uma restrição de unicidade for violada,
    /// para que o caso de uso responda com um erro de conflito em vez de uma excepção.
    /// </summary>
    Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken);
}
