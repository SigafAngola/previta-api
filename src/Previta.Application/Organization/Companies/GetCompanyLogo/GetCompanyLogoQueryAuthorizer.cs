using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Organization.Companies.GetCompanyLogo;

internal sealed class GetCompanyLogoQueryAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<GetCompanyLogoQuery>(access, Permissions.CompaniesRead);
