using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Organization.Workers.GetWorker;

internal sealed class GetWorkerQueryAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<GetWorkerQuery>(access, Permissions.WorkersRead);
