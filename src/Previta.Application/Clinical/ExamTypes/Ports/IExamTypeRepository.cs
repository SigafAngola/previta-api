using Previta.Application.Common;
using Previta.Domain.Clinical.ExamTypes;

namespace Previta.Application.Clinical.ExamTypes.Ports;

/// <summary>Catálogo de exames complementares do tenant activo (filtro global e RLS).</summary>
public interface IExamTypeRepository
{
    Task<ExamType?> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<PagedResult<ExamType>> ListAsync(ExamTypeListQuery query, CancellationToken cancellationToken);

    Task<IReadOnlyList<ExamType>> ListByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    /// <summary>Nomes já usados no catálogo, em minúsculas, para não duplicar.</summary>
    Task<IReadOnlySet<string>> ListNamesAsync(CancellationToken cancellationToken);

    Task<bool> NameExistsAsync(string name, Guid? exceptId, CancellationToken cancellationToken);

    void Add(ExamType type);
}

/// <summary>Filtros do catálogo, além de paginação, ordenação e pesquisa (q = nome).</summary>
public sealed record ExamTypeListQuery(PageRequest Page, ExamTypeStatus? Status, ExamTypeCategory? Category);

public static class ExamTypeSorting
{
    public const string Name = "name";
    public const string Category = "category";
    public const string CreatedAt = "createdAt";

    public static readonly SortOptions Options = new(new HashSet<string>(StringComparer.Ordinal) { Name, Category, CreatedAt }, Name);
}
