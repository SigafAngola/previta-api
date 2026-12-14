using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Statistics.GetOverview;

internal sealed class GetStatisticsOverviewQueryAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<GetStatisticsOverviewQuery>(access, Permissions.CompaniesRead);
