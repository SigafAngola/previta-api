using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Application.Identity.Ports;
using Previta.Application.Security;

namespace Previta.Application.Identity.ListSessions;

internal sealed class ListSessionsQueryHandler(ITenantContext context, ISessionRepository sessions, TimeProvider clock)
    : IQueryHandler<ListSessionsQuery, PagedResult<SessionDto>>
{
    public async Task<UseCaseResult<PagedResult<SessionDto>>> HandleAsync(ListSessionsQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (context.UserId is not { } userId)
        {
            return AccessErrors.Unauthenticated;
        }

        var page = PageRequest.Create(request.Page, request.PageSize, request.Sort, request.Search, SessionSorting.Options);
        if (page.IsFailure)
        {
            return page.Error;
        }

        var list = await sessions.ListActiveForUserAsync(userId, clock.GetUtcNow(), page.Value, cancellationToken);
        return UseCaseResult<PagedResult<SessionDto>>.Success(
            list.Map(s => new SessionDto(s.Id, s.StartedAt, s.LastUsedAt, s.ExpiresAt, s.UserAgent, s.Id == context.SessionId)));
    }
}
