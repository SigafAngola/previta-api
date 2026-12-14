using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Previta.Application.Common;
using Previta.Application.Support.Tickets;
using Previta.Application.Support.Tickets.Ports;
using Previta.Domain.Support.Tickets;

namespace Previta.Infrastructure.Persistence.Repositories;

/// <summary>
/// Tickets de suporte. Sem <c>crossTenant</c>, as consultas ficam no tenant activo (filtro global + RLS).
/// Com <c>crossTenant</c> (só agentes de plataforma), o filtro global é ignorado e a RLS deixa passar porque
/// a ligação tem <c>app.support_scope = 'all'</c>, definido a partir da permissão do utilizador autenticado.
/// </summary>
internal sealed class SupportTicketRepository(PrevitaDbContext db) : ISupportTicketRepository
{
    private static readonly Dictionary<string, Expression<Func<SupportTicket, object?>>> SortFields = new(StringComparer.Ordinal)
    {
        [TicketSorting.Number] = t => t.Number,
        [TicketSorting.Subject] = t => t.Subject,
        [TicketSorting.Status] = t => t.Status == TicketStatus.Open ? 0
            : t.Status == TicketStatus.InProgress ? 1
            : t.Status == TicketStatus.WaitingOnRequester ? 2
            : t.Status == TicketStatus.Resolved ? 3 : 4,
        [TicketSorting.Priority] = t => t.Priority == TicketPriority.Low ? 0
            : t.Priority == TicketPriority.Normal ? 1
            : t.Priority == TicketPriority.High ? 2 : 3,
        [TicketSorting.CreatedAt] = t => t.CreatedAt,
        [TicketSorting.UpdatedAt] = t => t.UpdatedAt,
        [TicketSorting.LastActivityAt] = t => t.LastActivityAt,
    };

    public Task<SupportTicket?> GetAsync(Guid id, bool crossTenant, CancellationToken cancellationToken) =>
        Tickets(crossTenant).Include(t => t.Messages).FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

    public Task<PagedResult<SupportTicket>> ListAsync(TicketListQuery query, TicketVisibility visibility, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var tickets = Visible(visibility);

        if (query.Statuses.Count > 0)
        {
            var statuses = query.Statuses.ToList();
            tickets = tickets.Where(t => statuses.Contains(t.Status));
        }

        if (query.Priority is { } priority)
        {
            tickets = tickets.Where(t => t.Priority == priority);
        }

        if (query.Category is { } category)
        {
            tickets = tickets.Where(t => t.Category == category);
        }

        if (query.Area is { } area)
        {
            tickets = tickets.Where(t => t.Area == area);
        }

        if (query.AssigneeUserId is { } assignee)
        {
            tickets = tickets.Where(t => t.AssigneeUserId == assignee);
        }

        if (query.Assigned is { } assigned)
        {
            tickets = assigned ? tickets.Where(t => t.AssigneeUserId != null) : tickets.Where(t => t.AssigneeUserId == null);
        }

        if (query.RequesterUserId is { } requester)
        {
            tickets = tickets.Where(t => t.RequesterUserId == requester);
        }

        if (query.ResourceId is { } resource)
        {
            tickets = tickets.Where(t => t.ResourceId == resource);
        }

        if (query.CreatedFrom is { } from)
        {
            var fromUtc = from.ToUniversalTime();
            tickets = tickets.Where(t => t.CreatedAt >= fromUtc);
        }

        if (query.CreatedTo is { } to)
        {
            var toUtc = to.ToUniversalTime();
            tickets = tickets.Where(t => t.CreatedAt <= toUtc);
        }

        if (query.Page.Search is { } search)
        {
            var pattern = QueryableExtensions.ContainsPattern(search);
            var number = long.TryParse(search.TrimStart('#'), out var n) ? n : (long?)null;
            tickets = tickets.Where(t => EF.Functions.ILike(t.Subject, pattern) || t.Number == number);
        }

        return tickets.OrderBySpec(query.Page.Sort, SortFields, t => t.Id).ToPagedAsync(query.Page, cancellationToken);
    }

    public async Task<IReadOnlyDictionary<TicketStatus, int>> CountByStatusAsync(TicketVisibility visibility, CancellationToken cancellationToken) =>
        await Visible(visibility)
            .GroupBy(t => t.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Status, x => x.Count, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, string>> GetDisplayNamesAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(userIds);
        if (userIds.Count == 0)
        {
            return new Dictionary<Guid, string>();
        }

        var ids = userIds.ToList();
        return await db.Users.AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, cancellationToken);
    }

    public void Add(SupportTicket ticket) => db.SupportTickets.Add(ticket);

    private IQueryable<SupportTicket> Tickets(bool crossTenant) =>
        crossTenant ? db.SupportTickets.IgnoreQueryFilters() : db.SupportTickets;

    private IQueryable<SupportTicket> Visible(TicketVisibility visibility)
    {
        ArgumentNullException.ThrowIfNull(visibility);

        var tickets = Tickets(visibility.CrossTenant).AsNoTracking();

        if (visibility.TenantFilter is { } tenant)
        {
            tickets = tickets.Where(t => t.TenantId == tenant);
        }

        if (visibility.RequesterOnly is { } requester)
        {
            tickets = tickets.Where(t => t.RequesterUserId == requester);
        }

        if (visibility.HideClinicalExceptRequester is { } me)
        {
            tickets = tickets.Where(t => t.Area != TicketArea.Clinical || t.RequesterUserId == me);
        }

        return tickets;
    }
}
