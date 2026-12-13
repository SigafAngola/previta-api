using Previta.Application.Common;
using Previta.Domain.Support.Tickets;

namespace Previta.Application.Support.Tickets;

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

/// <summary>Filtros da listagem, além de paginação, ordenação e pesquisa (q = assunto ou número).</summary>
public sealed record TicketListQuery(
    PageRequest Page,
    IReadOnlyCollection<TicketStatus> Statuses,
    TicketPriority? Priority,
    TicketCategory? Category,
    TicketArea? Area,
    Guid? AssigneeUserId,
    bool? Assigned,
    Guid? RequesterUserId,
    Guid? ResourceId,
    DateTimeOffset? CreatedFrom,
    DateTimeOffset? CreatedTo);

public static class TicketSorting
{
    public const string Number = "number";
    public const string Subject = "subject";
    public const string Status = "status";
    public const string Priority = "priority";
    public const string CreatedAt = "createdAt";
    public const string UpdatedAt = "updatedAt";
    public const string LastActivityAt = "lastActivityAt";

    public static readonly SortOptions Options = new(
        new HashSet<string>(StringComparer.Ordinal) { Number, Subject, Status, Priority, CreatedAt, UpdatedAt, LastActivityAt },
        "-" + LastActivityAt);
}

/// <summary>Filtros da listagem, tal como chegam da query string.</summary>
public sealed record TicketListFilters(
    string? Status,
    string? Priority,
    string? Category,
    string? Area,
    Guid? AssigneeUserId,
    bool? Assigned,
    bool? AssignedToMe,
    bool? Mine,
    Guid? RequesterUserId,
    Guid? ResourceId,
    Guid? TenantId,
    DateTimeOffset? CreatedFrom,
    DateTimeOffset? CreatedTo);

public sealed record TicketSummaryDto(
    Guid Id,
    long Number,
    Guid TenantId,
    string Subject,
    string Category,
    string Area,
    Guid? ResourceId,
    string Priority,
    string Status,
    Guid RequesterUserId,
    string? RequesterName,
    Guid? AssigneeUserId,
    string? AssigneeName,
    DateTimeOffset LastActivityAt,
    DateTimeOffset? FirstResponseAt,
    DateTimeOffset? ResolvedAt,
    DateTimeOffset? ClosedAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    long Version)
{
    public static TicketSummaryDto From(SupportTicket t, IReadOnlyDictionary<Guid, string> names)
    {
        ArgumentNullException.ThrowIfNull(t);
        ArgumentNullException.ThrowIfNull(names);
        return new(
            t.Id, t.Number, t.TenantId, t.Subject, t.Category.ToString(), t.Area.ToString(), t.ResourceId, t.Priority.ToString(), t.Status.ToString(),
            t.RequesterUserId, names.GetValueOrDefault(t.RequesterUserId),
            t.AssigneeUserId, t.AssigneeUserId is { } a ? names.GetValueOrDefault(a) : null,
            t.LastActivityAt, t.FirstResponseAt, t.ResolvedAt, t.ClosedAt, t.CreatedAt, t.UpdatedAt, t.Version);
    }
}

public sealed record TicketMessageDto(Guid Id, Guid AuthorUserId, string? AuthorName, string AuthorRole, string Body, bool IsInternal, DateTimeOffset CreatedAt)
{
    public static TicketMessageDto From(TicketMessage m, IReadOnlyDictionary<Guid, string> names)
    {
        ArgumentNullException.ThrowIfNull(m);
        ArgumentNullException.ThrowIfNull(names);
        return new(m.Id, m.AuthorUserId, names.GetValueOrDefault(m.AuthorUserId), m.AuthorRole.ToString(), m.Body, m.IsInternal, m.CreatedAt);
    }
}

/// <summary>
/// Ticket com a conversa. <c>ViewerRole</c> diz ao cliente se quem pede é Requester ou Agent;
/// <c>AllowedStatuses</c> lista os estados para onde pode mudar o ticket agora.
/// </summary>
public sealed record TicketDetailDto(
    TicketSummaryDto Ticket,
    string ViewerRole,
    IReadOnlyList<string> AllowedStatuses,
    IReadOnlyList<TicketMessageDto> Messages);

public sealed record TicketStatusCountsDto(int Total, IReadOnlyDictionary<string, int> ByStatus);

/// <summary>Pedido de abertura: sem TenantId nem requerente, que vêm sempre do contexto (sem mass assignment).</summary>
public sealed record OpenTicketCommand(string? Subject, string? Message, string? Category, string? Priority, string? Area, Guid? ResourceId);

public sealed record AddTicketMessageCommand(Guid TicketId, string? Body, bool Internal);
