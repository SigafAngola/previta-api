using Previta.Domain.Common;

namespace Previta.Domain.Support.Tickets;

/// <summary>
/// Mensagem de um ticket. As notas internas só são visíveis para quem gere tickets.
/// </summary>
public sealed class TicketMessage : Entity, ITenantOwned
{
    public const int BodyMaxLength = 10_000;

    internal TicketMessage(Guid id, Guid tenantId, Guid ticketId, Guid authorUserId, TicketAuthorRole authorRole, string body, bool isInternal, DateTimeOffset createdAt)
        : base(id)
    {
        TenantId = tenantId;
        TicketId = ticketId;
        AuthorUserId = authorUserId;
        AuthorRole = authorRole;
        Body = body;
        IsInternal = isInternal;
        CreatedAt = createdAt;
    }

    // Construtor para materialização pelo ORM.
    private TicketMessage()
    {
        Body = string.Empty;
    }

    public Guid TenantId { get; private set; }

    public Guid TicketId { get; private set; }

    public Guid AuthorUserId { get; private set; }

    public TicketAuthorRole AuthorRole { get; private set; }

    public string Body { get; private set; }

    public bool IsInternal { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    internal static Result<string> NormalizeBody(string? body)
    {
        var trimmed = body?.Trim() ?? string.Empty;
        if (trimmed.Length is 0 or > BodyMaxLength)
        {
            return SupportTicketErrors.BodyInvalid;
        }

        return trimmed;
    }
}
