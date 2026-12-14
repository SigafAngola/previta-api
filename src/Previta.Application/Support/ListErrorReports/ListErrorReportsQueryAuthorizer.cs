using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Support.ListErrorReports;

internal sealed class ListErrorReportsQueryAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<ListErrorReportsQuery>(access, Permissions.SupportRead);
