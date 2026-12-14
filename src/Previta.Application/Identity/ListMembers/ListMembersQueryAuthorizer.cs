using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Identity.ListMembers;

internal sealed class ListMembersQueryAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<ListMembersQuery>(access, Permissions.MembersRead);
