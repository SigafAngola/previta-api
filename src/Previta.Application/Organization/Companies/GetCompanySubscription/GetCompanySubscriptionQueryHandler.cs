using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Application.Organization.Companies.Ports;
using Previta.Application.Platform.Billing;
using Previta.Application.Platform.Billing.Ports;
using Previta.Application.Security;
using Previta.Domain.Identity;
using Previta.Domain.Organization.Companies;
using Previta.Domain.Platform.Billing;

namespace Previta.Application.Organization.Companies.GetCompanySubscription;

internal sealed class GetCompanySubscriptionQueryHandler(
    AccessControl access,
    ICompanyRepository companies,
    IBillingRepository billing,
    CompanyEmployeeLimits limits) : IQueryHandler<GetCompanySubscriptionQuery, SubscriptionDto>
{
    public async Task<UseCaseResult<SubscriptionDto>> HandleAsync(GetCompanySubscriptionQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var company = await companies.GetAsync(request.CompanyId, cancellationToken);
        if (company is null || !access.CanAccessCompany(Permissions.CompaniesManage, company.TenantId, company.Id).Allowed)
        {
            return CompanyErrors.NotFound;
        }

        var subscription = await billing.GetActiveSubscriptionAsync(company.Id, cancellationToken);
        return subscription is null || subscription.TenantId != company.TenantId
            ? BillingErrors.SubscriptionNotFound
            : UseCaseResult<SubscriptionDto>.Success(SubscriptionDto.From(subscription, limits.Today()));
    }
}
