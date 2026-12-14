using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Organization.Workers.DeactivateWorker;

internal sealed class DeactivateWorkerCommandAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<DeactivateWorkerCommand>(access, Permissions.WorkersManage);
