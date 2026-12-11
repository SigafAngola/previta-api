using Previta.Domain.Common;

namespace Previta.Domain.Support.Tickets;

/// <summary>
/// Pedido de suporte aberto por um utilizador de um tenant e respondido por quem gere tickets
/// (administração do tenant ou suporte da plataforma). Um ticket pertence sempre a um tenant.
/// O texto é escrito por pessoas e não deve conter dados clínicos; a área serve só para encaminhar.
/// </summary>
public sealed class SupportTicket : AggregateRoot, ITenantOwned
{
    public const int SubjectMaxLength = 200;

    private readonly List<TicketMessage> _messages = [];

    private SupportTicket(
        Guid id,
        Guid tenantId,
        Guid requesterUserId,
        string subject,
        TicketCategory category,
        TicketPriority priority,
        TicketArea area,
        Guid? resourceId,
        DateTimeOffset now)
        : base(id)
    {
        TenantId = tenantId;
        RequesterUserId = requesterUserId;
        Subject = subject;
        Category = category;
        Priority = priority;
        Area = area;
        ResourceId = resourceId;
        Status = TicketStatus.Open;
        LastActivityAt = now;
    }

    // Construtor para materialização pelo ORM.
    private SupportTicket()
    {
        Subject = string.Empty;
    }

    /// <summary>Número sequencial legível (ex.: 1024), atribuído pela base de dados.</summary>
    public long Number { get; private set; }

    public Guid TenantId { get; private set; }

    public Guid RequesterUserId { get; private set; }

    public Guid? AssigneeUserId { get; private set; }

    public string Subject { get; private set; }

    public TicketCategory Category { get; private set; }

    public TicketPriority Priority { get; private set; }

    public TicketArea Area { get; private set; }

    /// <summary>Identificador opcional do registo concreto a que o ticket se refere, dentro da área.</summary>
    public Guid? ResourceId { get; private set; }

    public TicketStatus Status { get; private set; }

    public DateTimeOffset LastActivityAt { get; private set; }

    public DateTimeOffset? FirstResponseAt { get; private set; }

    public DateTimeOffset? ResolvedAt { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    public IReadOnlyList<TicketMessage> Messages => _messages.AsReadOnly();

    public static Result<SupportTicket> Open(
        Guid id,
        Guid tenantId,
        Guid requesterUserId,
        string? subject,
        TicketCategory category,
        TicketPriority priority,
        TicketArea area,
        Guid? resourceId,
        string? body,
        DateTimeOffset now)
    {
        var trimmedSubject = subject?.Trim() ?? string.Empty;
        if (trimmedSubject.Length is 0 or > SubjectMaxLength)
        {
            return SupportTicketErrors.SubjectInvalid;
        }

        var normalizedBody = TicketMessage.NormalizeBody(body);
        if (normalizedBody.IsFailure)
        {
            return normalizedBody.Error;
        }

        if (tenantId == Guid.Empty || requesterUserId == Guid.Empty)
        {
            throw new ArgumentException("O tenant e o requerente são obrigatórios.");
        }

        var ticket = new SupportTicket(id, tenantId, requesterUserId, trimmedSubject, category, priority, area, resourceId == Guid.Empty ? null : resourceId, now);
        ticket._messages.Add(new TicketMessage(Guid.CreateVersion7(), tenantId, id, requesterUserId, TicketAuthorRole.Requester, normalizedBody.Value, isInternal: false, now));
        ticket.Raise(new SupportTicketOpened(id, tenantId, area, priority, now));
        return ticket;
    }

    /// <summary>
    /// Acrescenta uma mensagem. A resposta do requerente reabre um ticket resolvido ou à espera dele;
    /// a resposta pública de um agente passa o ticket para "à espera do requerente". Notas internas não mudam o estado.
    /// </summary>
    public Result<TicketMessage> AddMessage(Guid authorUserId, TicketAuthorRole role, string? body, bool isInternal, DateTimeOffset now)
    {
        if (Status == TicketStatus.Closed)
        {
            return SupportTicketErrors.Closed;
        }

        if (isInternal && role == TicketAuthorRole.Requester)
        {
            return SupportTicketErrors.RequesterCannotAddInternalNote;
        }

        var normalizedBody = TicketMessage.NormalizeBody(body);
        if (normalizedBody.IsFailure)
        {
            return normalizedBody.Error;
        }

        var message = new TicketMessage(Guid.CreateVersion7(), TenantId, Id, authorUserId, role, normalizedBody.Value, isInternal, now);
        _messages.Add(message);
        Raise(new SupportTicketReplied(Id, TenantId, role, isInternal, now));

        if (isInternal)
        {
            return message;
        }

        LastActivityAt = now;

        if (role == TicketAuthorRole.Requester)
        {
            if (Status is TicketStatus.WaitingOnRequester or TicketStatus.Resolved)
            {
                MoveTo(TicketStatus.Open, now);
            }
        }
        else
        {
            FirstResponseAt ??= now;
            if (Status is TicketStatus.Open or TicketStatus.InProgress)
            {
                MoveTo(TicketStatus.WaitingOnRequester, now);
            }
        }

        return message;
    }

    /// <summary>
    /// Muda o estado. Agentes podem escolher qualquer estado; o requerente só pode fechar o seu ticket
    /// ou reabri-lo depois de resolvido. Um ticket fechado não muda mais.
    /// </summary>
    public Result ChangeStatus(TicketStatus target, TicketAuthorRole by, DateTimeOffset now)
    {
        if (Status == TicketStatus.Closed)
        {
            return Result.Failure(SupportTicketErrors.Closed);
        }

        if (Status == target)
        {
            return Result.Failure(SupportTicketErrors.SameStatus);
        }

        if (by == TicketAuthorRole.Requester
            && target != TicketStatus.Closed
            && !(Status == TicketStatus.Resolved && target == TicketStatus.Open))
        {
            return Result.Failure(SupportTicketErrors.InvalidTransition);
        }

        MoveTo(target, now);
        LastActivityAt = now;
        return Result.Success();
    }

    /// <summary>Atribui (ou retira, com <c>null</c>) o agente responsável. Um ticket aberto passa a "em curso".</summary>
    public Result Assign(Guid? assigneeUserId, DateTimeOffset now)
    {
        if (Status == TicketStatus.Closed)
        {
            return Result.Failure(SupportTicketErrors.Closed);
        }

        AssigneeUserId = assigneeUserId == Guid.Empty ? null : assigneeUserId;
        Raise(new SupportTicketAssigned(Id, TenantId, AssigneeUserId, now));

        if (AssigneeUserId is not null && Status == TicketStatus.Open)
        {
            MoveTo(TicketStatus.InProgress, now);
        }

        LastActivityAt = now;
        return Result.Success();
    }

    public Result ChangePriority(TicketPriority priority)
    {
        if (Status == TicketStatus.Closed)
        {
            return Result.Failure(SupportTicketErrors.Closed);
        }

        Priority = priority;
        return Result.Success();
    }

    private void MoveTo(TicketStatus target, DateTimeOffset now)
    {
        var from = Status;
        Status = target;
        ResolvedAt = target == TicketStatus.Resolved ? now : target == TicketStatus.Closed ? ResolvedAt : null;
        ClosedAt = target == TicketStatus.Closed ? now : null;
        Raise(new SupportTicketStatusChanged(Id, TenantId, from, target, now));
    }
}
