using Previta.Application.Common;
using Previta.Domain.Organization.Workers;

namespace Previta.Application.Organization.Workers.Ports;

/// <summary>
/// Porta de persistência do agregado Worker. Todas as consultas são limitadas ao tenant activo
/// (filtro global do EF Core e RLS no PostgreSQL).
/// </summary>
public interface IWorkerRepository
{
    Task<Worker?> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Modelo de leitura com o nome da empresa.</summary>
    Task<WorkerDto?> GetViewAsync(Guid id, CancellationToken cancellationToken);

    /// <param name="restrictTo">Âmbito de empresas da membership (ABAC); vazio = todas as do tenant.</param>
    Task<PagedResult<WorkerDto>> ListAsync(WorkerListQuery query, IReadOnlyList<Guid> restrictTo, CancellationToken cancellationToken);

    /// <summary>Documento já usado por outro trabalhador do tenant (excepto <paramref name="exceptId"/>).</summary>
    Task<bool> DocumentNumberExistsAsync(string documentNumber, Guid? exceptId, CancellationToken cancellationToken);

    /// <summary>Número de colaborador já usado na mesma empresa (excepto <paramref name="exceptId"/>).</summary>
    Task<bool> EmployeeNumberExistsAsync(Guid companyId, string employeeNumber, Guid? exceptId, CancellationToken cancellationToken);

    void Add(Worker worker);
}

/// <summary>Filtros da listagem, além de paginação, ordenação e pesquisa.</summary>
public sealed record WorkerListQuery(
    PageRequest Page,
    WorkerStatus? Status,
    Guid? CompanyId,
    string? FullName,
    string? DocumentNumber,
    string? EmployeeNumber,
    string? JobTitle,
    DateOnly? CreatedDate);

public static class WorkerSorting
{
    public const string FullName = "fullName";
    public const string DocumentNumber = "documentNumber";
    public const string CreatedAt = "createdAt";

    public static readonly SortOptions Options = new(new HashSet<string>(StringComparer.Ordinal) { FullName, DocumentNumber, CreatedAt }, FullName);
}
