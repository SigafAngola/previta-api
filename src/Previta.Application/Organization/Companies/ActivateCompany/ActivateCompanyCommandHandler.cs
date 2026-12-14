using Previta.Application.Abstractions.Messaging;
using Previta.Application.Billing.Ports;
using Previta.Application.Common;
using Previta.Domain.Billing;
using Previta.Domain.Organization.Companies;

namespace Previta.Application.Organization.Companies.ActivateCompany;

internal sealed class ActivateCompanyCommandHandler(
    CompanyAdministration administration,
    Ports.ICompanyRepository companies,
    ILicenseRepository licenses,
    TimeProvider timeProvider) : ICommandHandler<ActivateCompanyCommand, CompanyDto>
{
    public async Task<UseCaseResult<CompanyDto>> HandleAsync(ActivateCompanyCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var company = await companies.GetAsync(request.CompanyId, cancellationToken);
        if (company is null)
        {
            return CompanyErrors.NotFound;
        }

        var today = LicenseCalendar.Today(timeProvider.GetUtcNow());
        var activeLicense = (await licenses.ListByTargetAsync(LicenseTarget.Company, company.Id, cancellationToken))
            .Any(license => license.Status == LicenseStatus.Active && license.ValidFrom <= today && license.ValidUntil >= today);
        if (!activeLicense)
        {
            return LicenseErrors.ActiveRequired;
        }

        return await administration.ChangeAsync(
            request.CompanyId,
            request.ExpectedVersion,
            ActivateCompanyCommand.AuditAction,
            current => current.Activate(),
            cancellationToken);
    }
}
