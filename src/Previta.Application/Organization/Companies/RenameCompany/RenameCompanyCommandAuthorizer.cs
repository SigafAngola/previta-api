using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Organization.Companies.RenameCompany;

internal sealed class RenameCompanyCommandAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<RenameCompanyCommand>(access, Permissions.CompaniesManage);
