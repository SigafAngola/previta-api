using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Organization.Workers.ActivateWorker;

internal sealed class ActivateWorkerCommandAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<ActivateWorkerCommand>(access, Permissions.WorkersManage);
