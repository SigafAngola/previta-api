using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Application.Identity.Ports;
using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Identity.GetMember;

internal sealed class GetMemberQueryHandler(ITenantContext context, AccessControl access, IMembershipRepository memberships, IUserRepository users)
    : IQueryHandler<GetMemberQuery, MemberView>
{
    public async Task<UseCaseResult<MemberView>> HandleAsync(GetMemberQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (context.TenantId is not { } tenantId)
        {
            return AccessErrors.TenantRequired;
        }

        // Membership de outro tenant ou fora do âmbito de quem pede responde 404, como se não existisse (anti-IDOR).
        var membership = await memberships.GetInTenantAsync(tenantId, request.MembershipId, cancellationToken);
        if (membership is not null && !access.CoversScope(membership.CompanyScope.ToList()))
        {
            membership = null;
        }

        var user = membership is null ? null : await users.GetByIdAsync(membership.UserId, cancellationToken);
        return membership is null || user is null
            ? IdentityErrors.MembershipNotFound
            : UseCaseResult<MemberView>.Success(MemberView.From(membership, user));
    }
}
