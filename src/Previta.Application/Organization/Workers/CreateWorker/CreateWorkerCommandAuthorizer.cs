using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Organization.Workers.CreateWorker;

internal sealed class CreateWorkerCommandAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<CreateWorkerCommand>(access, Permissions.WorkersManage);
