using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Organization.Companies.ListCompanies;

internal sealed class ListCompaniesQueryAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<ListCompaniesQuery>(access, Permissions.CompaniesRead);
