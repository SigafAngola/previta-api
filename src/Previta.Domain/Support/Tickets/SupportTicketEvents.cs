using Previta.Domain.Common;

namespace Previta.Domain.Support.Tickets;

public sealed record SupportTicketOpened(Guid TicketId, Guid TenantId, TicketArea Area, TicketPriority Priority, DateTimeOffset OccurredAt)
    : IDomainEvent
{
    public Guid EventId { get; } = Guid.CreateVersion7();
}

public sealed record SupportTicketReplied(Guid TicketId, Guid TenantId, TicketAuthorRole AuthorRole, bool IsInternal, DateTimeOffset OccurredAt)
    : IDomainEvent
{
    public Guid EventId { get; } = Guid.CreateVersion7();
}

public sealed record SupportTicketStatusChanged(Guid TicketId, Guid TenantId, TicketStatus From, TicketStatus To, DateTimeOffset OccurredAt)
    : IDomainEvent
{
    public Guid EventId { get; } = Guid.CreateVersion7();
}

public sealed record SupportTicketAssigned(Guid TicketId, Guid TenantId, Guid? AssigneeUserId, DateTimeOffset OccurredAt)
    : IDomainEvent
{
    public Guid EventId { get; } = Guid.CreateVersion7();
}
