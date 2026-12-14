using Previta.Application.Common;
using Previta.Domain.Support.Tickets;

namespace Previta.Application.Support.Tickets.Ports;

/// <summary>
/// Porta de persistência dos tickets. Fora do modo cross-tenant, as consultas ficam limitadas ao tenant activo
/// (filtro global do EF Core e RLS no PostgreSQL).
/// </summary>
public interface ISupportTicketRepository
{
    Task<SupportTicket?> GetAsync(Guid id, bool crossTenant, CancellationToken cancellationToken);

    Task<PagedResult<SupportTicket>> ListAsync(TicketListQuery query, TicketVisibility visibility, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<TicketStatus, int>> CountByStatusAsync(TicketVisibility visibility, CancellationToken cancellationToken);

    /// <summary>Nomes de apresentação dos utilizadores, para mostrar quem escreveu sem expor o email.</summary>
    Task<IReadOnlyDictionary<Guid, string>> GetDisplayNamesAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken);

    void Add(SupportTicket ticket);
}
