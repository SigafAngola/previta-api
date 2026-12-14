using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;

namespace Previta.Application.Support.ListErrorReports;

/// <summary>Erros recentes da organização, paginados (por omissão, os mais recentes primeiro).</summary>
public sealed record ListErrorReportsQuery(int? Page, int? PageSize, string? Sort, string? Search, int? Status)
    : IQuery<PagedResult<ErrorReportDto>>;
