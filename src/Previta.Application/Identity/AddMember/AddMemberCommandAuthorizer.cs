using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Identity.AddMember;

internal sealed class AddMemberCommandAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<AddMemberCommand>(access, Permissions.MembersManage);
