using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Application.Organization.Companies.Ports;
using Previta.Application.Security;
using Previta.Domain.Organization.Companies;

namespace Previta.Application.Organization.Companies.ListCompanies;

internal sealed class ListCompaniesQueryHandler(ITenantContext context, ICompanyRepository companies, CompanyEmployeeLimits limits)
    : IQueryHandler<ListCompaniesQuery, PagedResult<CompanyDto>>
{
    public async Task<UseCaseResult<PagedResult<CompanyDto>>> HandleAsync(ListCompaniesQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var page = PageRequest.Create(request.Page, request.PageSize, request.Sort, request.Search, CompanySorting.Options);
        if (page.IsFailure)
        {
            return page.Error;
        }

        var status = FilterParsing.ParseEnum<CompanyStatus>(request.Status, "status");
        if (status.IsFailure)
        {
            return status.Error;
        }

        // ABAC: memberships com âmbito só vêem as suas empresas.
        var result = await companies.ListAsync(new CompanyListQuery(page.Value, status.Value), context.CompanyScope, cancellationToken);
        var employeeLimits = await limits.ForAsync([.. result.Items.Select(c => c.Id)], cancellationToken);
        return UseCaseResult<PagedResult<CompanyDto>>.Success(
            result.Map(c => CompanyDto.From(c, employeeLimits.TryGetValue(c.Id, out var limit) ? limit : null)));
    }
}
