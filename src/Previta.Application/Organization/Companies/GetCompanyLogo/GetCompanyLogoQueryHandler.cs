using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Application.Organization.Companies.Ports;
using Previta.Application.Security;
using Previta.Domain.Identity;
using Previta.Domain.Organization.Companies;

namespace Previta.Application.Organization.Companies.GetCompanyLogo;

internal sealed class GetCompanyLogoQueryHandler(AccessControl access, ICompanyRepository companies) : IQueryHandler<GetCompanyLogoQuery, CompanyLogoFile>
{
    public async Task<UseCaseResult<CompanyLogoFile>> HandleAsync(GetCompanyLogoQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var company = await companies.GetAsync(request.CompanyId, cancellationToken);
        if (company is null || !access.CanAccessCompany(Permissions.CompaniesRead, company.TenantId, company.Id).Allowed)
        {
            return CompanyErrors.NotFound;
        }

        var logo = await companies.GetLogoAsync(company.Id, cancellationToken);
        return logo is null
            ? CompanyErrors.LogoNotFound
            : UseCaseResult<CompanyLogoFile>.Success(new CompanyLogoFile(logo.ContentType, logo.Content));
    }
}
