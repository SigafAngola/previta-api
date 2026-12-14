using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Organization.Companies.ActivateCompany;

internal sealed class ActivateCompanyCommandAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<ActivateCompanyCommand>(access, Permissions.CompaniesManage);
