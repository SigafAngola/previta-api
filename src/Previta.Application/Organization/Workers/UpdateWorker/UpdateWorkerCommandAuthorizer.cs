using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Organization.Workers.UpdateWorker;

internal sealed class UpdateWorkerCommandAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<UpdateWorkerCommand>(access, Permissions.WorkersManage);
