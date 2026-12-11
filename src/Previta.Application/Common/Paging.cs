using Previta.Domain.Common;

namespace Previta.Application.Common;

/// <summary>
/// Convenção comum de listagem para todos os endpoints (ADR-016):
/// <c>page</c> (1..), <c>pageSize</c> (1..100, por omissão 20), <c>sort</c> (campo da allow-list,
/// prefixo <c>-</c> para descendente) e <c>q</c> (pesquisa de texto). Filtros específicos ficam em cada endpoint.
/// </summary>
public sealed record PageRequest
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;
    public const int MaxSearchLength = 100;

    private PageRequest(int page, int pageSize, SortSpec sort, string? search)
    {
        Page = page;
        PageSize = pageSize;
        Sort = sort;
        Search = search;
    }

    public int Page { get; }

    public int PageSize { get; }

    public SortSpec Sort { get; }

    /// <summary>Texto de pesquisa já normalizado (sem espaços nas pontas), ou nulo.</summary>
    public string? Search { get; }

    public int Skip => (Page - 1) * PageSize;

    public static Result<PageRequest> Create(int? page, int? pageSize, string? sort, string? search, SortOptions sortOptions)
    {
        ArgumentNullException.ThrowIfNull(sortOptions);

        var p = page ?? 1;
        var size = pageSize ?? DefaultPageSize;
        if (p < 1 || p > 100_000)
        {
            return PagingErrors.InvalidPage;
        }

        if (size < 1 || size > MaxPageSize)
        {
            return PagingErrors.InvalidPageSize;
        }

        var q = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        if (q is { Length: > MaxSearchLength })
        {
            return PagingErrors.SearchTooLong;
        }

        var parsed = SortSpec.Parse(sort, sortOptions);
        return parsed.IsFailure ? parsed.Error : new PageRequest(p, size, parsed.Value, q);
    }
}

/// <summary>Campos ordenáveis de um endpoint e a ordenação por omissão.</summary>
public sealed record SortOptions(IReadOnlySet<string> Allowed, string Default);

public sealed record SortSpec(string Field, bool Descending)
{
    public static Result<SortSpec> Parse(string? value, SortOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var raw = string.IsNullOrWhiteSpace(value) ? options.Default : value.Trim();
        var descending = raw.StartsWith('-');
        var field = descending ? raw[1..] : raw;
        var match = options.Allowed.FirstOrDefault(a => string.Equals(a, field, StringComparison.OrdinalIgnoreCase));

        return match is null
            ? Error.Validation(PagingErrors.InvalidSortCode, $"Ordenação inválida. Campos permitidos: {string.Join(", ", options.Allowed.Order(StringComparer.Ordinal))} (prefixo '-' para descendente).")
            : new SortSpec(match, descending);
    }
}

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, long TotalCount)
{
    public int TotalPages => PageSize == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);

    public bool HasNextPage => Page < TotalPages;

    public PagedResult<TOut> Map<TOut>(Func<T, TOut> map) => new(Items.Select(map).ToList(), Page, PageSize, TotalCount);
}

public static class PagingErrors
{
    public const string InvalidSortCode = "PAGING.INVALID_SORT";

    public static readonly Error InvalidPage =
        Error.Validation("PAGING.INVALID_PAGE", "O parâmetro page tem de ser um número a partir de 1.");

    public static readonly Error InvalidPageSize =
        Error.Validation("PAGING.INVALID_PAGE_SIZE", $"O parâmetro pageSize tem de estar entre 1 e {PageRequest.MaxPageSize}.");

    public static readonly Error SearchTooLong =
        Error.Validation("PAGING.SEARCH_TOO_LONG", $"O parâmetro q tem no máximo {PageRequest.MaxSearchLength} caracteres.");
}

/// <summary>Conversão de filtros de texto para valores do domínio, com erro de validação claro.</summary>
public static class FilterParsing
{
    public static Result<TEnum?> ParseEnum<TEnum>(string? value, string parameter)
        where TEnum : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return Result<TEnum?>.Success(null);
        }

        return Enum.TryParse<TEnum>(value.Trim(), ignoreCase: true, out var parsed) && Enum.IsDefined(parsed)
            ? Result<TEnum?>.Success(parsed)
            : Error.Validation("FILTER.INVALID", $"Valor inválido para {parameter}. Valores permitidos: {string.Join(", ", Enum.GetNames<TEnum>())}.");
    }
}
