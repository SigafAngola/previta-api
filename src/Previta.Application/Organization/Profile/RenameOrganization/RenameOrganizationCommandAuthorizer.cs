using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Organization.Profile.RenameOrganization;

internal sealed class RenameOrganizationCommandAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<RenameOrganizationCommand>(access, Permissions.OrganizationManage);
