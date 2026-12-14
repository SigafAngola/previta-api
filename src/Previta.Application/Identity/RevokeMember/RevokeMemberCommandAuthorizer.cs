using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Identity.RevokeMember;

internal sealed class RevokeMemberCommandAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<RevokeMemberCommand>(access, Permissions.MembersManage);
