using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Previta.Application.Clinical.ExamTypes.Ports;
using Previta.Application.Common;
using Previta.Domain.Clinical.ExamTypes;

namespace Previta.Infrastructure.Persistence.Repositories;

/// <summary>Catálogo de exames complementares: filtro global de tenant e RLS em <c>clinical.exam_types</c>.</summary>
internal sealed class ExamTypeRepository(PrevitaDbContext db) : IExamTypeRepository
{
    private static readonly Dictionary<string, Expression<Func<ExamType, object?>>> SortFields = new(StringComparer.Ordinal)
    {
        [ExamTypeSorting.Name] = t => t.Name,
        [ExamTypeSorting.Category] = t => t.Category,
        [ExamTypeSorting.CreatedAt] = t => t.CreatedAt,
    };

    public Task<ExamType?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.ExamTypes.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

    public Task<PagedResult<ExamType>> ListAsync(ExamTypeListQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var types = db.ExamTypes.AsNoTracking();
        if (query.Status is { } status)
        {
            types = types.Where(t => t.Status == status);
        }

        if (query.Category is { } category)
        {
            types = types.Where(t => t.Category == category);
        }

        if (query.Page.Search is { } search)
        {
            var pattern = QueryableExtensions.ContainsPattern(search);
            types = types.Where(t => EF.Functions.ILike(t.Name, pattern));
        }

        return types.OrderBySpec(query.Page.Sort, SortFields, t => t.Id).ToPagedAsync(query.Page, cancellationToken);
    }

    public async Task<IReadOnlyList<ExamType>> ListByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var distinct = ids.Distinct().ToList();
        return await db.ExamTypes.Where(t => distinct.Contains(t.Id)).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlySet<string>> ListNamesAsync(CancellationToken cancellationToken)
    {
        var names = await db.ExamTypes.AsNoTracking().Select(t => t.Name.ToLower()).ToListAsync(cancellationToken);
        return names.ToHashSet(StringComparer.Ordinal);
    }

    public Task<bool> NameExistsAsync(string name, Guid? exceptId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(name);

        // ILIKE sem curingas = igualdade sem distinguir maiúsculas (o índice único usa lower(name)).
        var exact = QueryableExtensions.ContainsPattern(name)[1..^1];
        return db.ExamTypes.AnyAsync(t => EF.Functions.ILike(t.Name, exact) && (exceptId == null || t.Id != exceptId), cancellationToken);
    }

    public void Add(ExamType type) => db.ExamTypes.Add(type);
}
