using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Support.GetErrorReport;

internal sealed class GetErrorReportQueryAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<GetErrorReportQuery>(access, Permissions.SupportRead);
