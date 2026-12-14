using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Application.Identity.Ports;
using Previta.Application.Platform.Tenants.Ports;
using Previta.Application.Security;

namespace Previta.Application.Identity.GetMe;

internal sealed class GetMeQueryHandler(ITenantContext context, IUserRepository users, IMembershipRepository memberships, ITenantRepository tenants)
    : IQueryHandler<GetMeQuery, MeDto>
{
    public async Task<UseCaseResult<MeDto>> HandleAsync(GetMeQuery request, CancellationToken cancellationToken)
    {
        if (context.UserId is not { } userId)
        {
            return AccessErrors.Unauthenticated;
        }

        var user = await users.GetByIdAsync(userId, cancellationToken);
        if (user is null)
        {
            return AccessErrors.Unauthenticated;
        }

        var list = await memberships.ListActiveForUserAsync(userId, cancellationToken);
        var tenantsById = (await tenants.ListByIdsAsync(list.Select(m => m.TenantId).ToList(), cancellationToken)).ToDictionary(t => t.Id);
        return UseCaseResult<MeDto>.Success(new MeDto(
            user.Id,
            user.Email.Value,
            user.DisplayName,
            context.TenantId,
            context.Permissions.Order(StringComparer.Ordinal).ToList(),
            list.Where(m => tenantsById.ContainsKey(m.TenantId))
                .Select(m =>
                {
                    var tenant = tenantsById[m.TenantId];
                    return new MembershipSummaryDto(m.Id, m.TenantId, tenant.Name, tenant.Code.Value, tenant.Status.ToString(), m.Roles, m.CompanyScope);
                })
                .ToList()));
    }
}
