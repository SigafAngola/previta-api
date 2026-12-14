using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Identity.GetMember;

internal sealed class GetMemberQueryAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<GetMemberQuery>(access, Permissions.MembersRead);
