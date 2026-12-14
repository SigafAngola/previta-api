using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Organization.Workers.ListWorkers;

internal sealed class ListWorkersQueryAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<ListWorkersQuery>(access, Permissions.WorkersRead);
