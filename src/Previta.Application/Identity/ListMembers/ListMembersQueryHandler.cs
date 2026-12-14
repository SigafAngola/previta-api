using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Application.Identity.Ports;
using Previta.Application.Security;

namespace Previta.Application.Identity.ListMembers;

internal sealed class ListMembersQueryHandler(ITenantContext context, IMembershipRepository memberships)
    : IQueryHandler<ListMembersQuery, PagedResult<MemberView>>
{
    public async Task<UseCaseResult<PagedResult<MemberView>>> HandleAsync(ListMembersQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (context.TenantId is not { } tenantId)
        {
            return AccessErrors.TenantRequired;
        }

        var query = MemberListFilters.Parse(request.Page, request.PageSize, request.Sort, request.Search, request.Role, request.Status);
        if (query.IsFailure)
        {
            return query.Error;
        }

        // ABAC: um MANAGER só vê os membros das empresas que gere.
        var filters = context.CompanyScope.Count > 0 ? query.Value with { WithinScope = context.CompanyScope } : query.Value;
        return UseCaseResult<PagedResult<MemberView>>.Success(await memberships.ListForTenantAsync(tenantId, filters, cancellationToken));
    }
}
