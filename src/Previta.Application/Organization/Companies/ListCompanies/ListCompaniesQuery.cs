using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;

namespace Previta.Application.Organization.Companies.ListCompanies;

/// <summary>Empresas do tenant activo, paginadas (ADR-016) e limitadas ao âmbito da membership.</summary>
public sealed record ListCompaniesQuery(int? Page, int? PageSize, string? Sort, string? Search, string? Status)
    : IQuery<PagedResult<CompanyDto>>;
