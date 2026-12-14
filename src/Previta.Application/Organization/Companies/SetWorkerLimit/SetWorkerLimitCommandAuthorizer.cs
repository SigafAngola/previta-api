using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Organization.Companies.SetWorkerLimit;

internal sealed class SetWorkerLimitCommandAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<SetWorkerLimitCommand>(access, Permissions.CompanyLimitsManage);
