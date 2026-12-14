using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;

namespace Previta.Application.Clinical.ExamTypes.ListExamTypes;

/// <summary>Catálogo de exames complementares, paginado. Filtros por estado e categoria; q pesquisa o nome.</summary>
public sealed record ListExamTypesQuery(int? Page, int? PageSize, string? Sort, string? Search, string? Status, string? Category)
    : IQuery<PagedResult<ExamTypeDto>>;
