using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Application.Organization.Companies.Ports;
using Previta.Application.Security;
using Previta.Domain.Identity;
using Previta.Domain.Organization.Companies;

namespace Previta.Application.Organization.Companies.GetCompany;

internal sealed class GetCompanyQueryHandler(AccessControl access, ICompanyRepository companies, CompanyEmployeeLimits limits) : IQueryHandler<GetCompanyQuery, CompanyDto>
{
    public async Task<UseCaseResult<CompanyDto>> HandleAsync(GetCompanyQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        // ABAC sobre o recurso carregado: outro tenant ou fora do âmbito responde 404 (anti-IDOR).
        var company = await companies.GetAsync(request.CompanyId, cancellationToken);
        if (company is null || !access.CanAccessCompany(Permissions.CompaniesRead, company.TenantId, company.Id).Allowed)
        {
            return CompanyErrors.NotFound;
        }

        return UseCaseResult<CompanyDto>.Success(CompanyDto.From(company, await limits.ForAsync(company.Id, cancellationToken)));
    }
}
