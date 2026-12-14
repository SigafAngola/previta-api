using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Application.Security;

namespace Previta.Application.Identity.ListSessions;

/// <summary>Sessões activas do utilizador autenticado.</summary>
public sealed record ListSessionsQuery(int? Page, int? PageSize, string? Sort, string? Search)
    : IQuery<PagedResult<SessionDto>>, IRequireAuthenticatedUser;

public sealed record SessionDto(Guid Id, DateTimeOffset StartedAt, DateTimeOffset LastUsedAt, DateTimeOffset ExpiresAt, string? UserAgent, bool Current);

public static class SessionSorting
{
    public const string StartedAt = "startedAt";
    public const string LastUsedAt = "lastUsedAt";
    public const string ExpiresAt = "expiresAt";

    public static readonly SortOptions Options = new(
        new HashSet<string>(StringComparer.Ordinal) { StartedAt, LastUsedAt, ExpiresAt },
        $"-{LastUsedAt}");
}
