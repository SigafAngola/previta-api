using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Previta.Application.Common;

namespace Previta.Infrastructure.Persistence;

internal static class QueryableExtensions
{
    /// <summary>
    /// Aplica a ordenação pedida (já validada contra a allow-list) com desempate por Id, para páginas estáveis.
    /// </summary>
    public static IOrderedQueryable<T> OrderBySpec<T>(
        this IQueryable<T> query,
        SortSpec sort,
        IReadOnlyDictionary<string, Expression<Func<T, object?>>> fields,
        Expression<Func<T, Guid>> tieBreaker)
    {
        ArgumentNullException.ThrowIfNull(sort);
        ArgumentNullException.ThrowIfNull(fields);

        var key = fields[sort.Field];
        var ordered = sort.Descending ? query.OrderByDescending(key) : query.OrderBy(key);
        return ordered.ThenBy(tieBreaker);
    }

    public static async Task<PagedResult<T>> ToPagedAsync<T>(this IQueryable<T> query, PageRequest page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);

        var total = await query.LongCountAsync(cancellationToken);
        var items = await query.Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        return new PagedResult<T>(items, page.Page, page.PageSize, total);
    }

    /// <summary>Padrão para ILIKE com os caracteres especiais escapados.</summary>
    public static string ContainsPattern(string search) =>
        "%" + search.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal) + "%";
}
