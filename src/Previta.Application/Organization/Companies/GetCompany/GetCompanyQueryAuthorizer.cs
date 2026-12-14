using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Organization.Companies.GetCompany;

internal sealed class GetCompanyQueryAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<GetCompanyQuery>(access, Permissions.CompaniesRead);
