using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Identity.ChangeMemberAccess;

internal sealed class ChangeMemberAccessCommandAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<ChangeMemberAccessCommand>(access, Permissions.MembersManage);
