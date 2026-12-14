using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Organization.Companies.GetCompanySubscription;

internal sealed class GetCompanySubscriptionQueryAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<GetCompanySubscriptionQuery>(access, Permissions.CompaniesManage);
