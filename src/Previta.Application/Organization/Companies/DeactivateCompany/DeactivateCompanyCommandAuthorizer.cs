using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Organization.Companies.DeactivateCompany;

internal sealed class DeactivateCompanyCommandAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<DeactivateCompanyCommand>(access, Permissions.CompaniesManage);
