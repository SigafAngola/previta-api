using FluentValidation;
using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Persistence;
using Previta.Application.Common;
using Previta.Application.Security;
using Previta.Application.Support.Tickets.Ports;
using Previta.Domain.Common;
using Previta.Domain.Identity;
using Previta.Domain.Support.Tickets;

namespace Previta.Application.Support.Tickets;

public sealed class OpenTicketValidator : AbstractValidator<OpenTicketCommand>
{
    public OpenTicketValidator()
    {
        RuleFor(c => c.Subject).NotEmpty().MaximumLength(SupportTicket.SubjectMaxLength);
        RuleFor(c => c.Message).NotEmpty().MaximumLength(TicketMessage.BodyMaxLength);
    }
}

/// <summary>
/// Casos de uso da área de suporte. A autorização é verificada aqui (não só no endpoint) e tickets que o
/// utilizador não pode ver respondem 404, para não revelar que existem.
/// </summary>
public sealed class SupportTicketHandlers(
    IValidator<OpenTicketCommand> openValidator,
    ITenantContext context,
    AccessControl access,
    SupportTicketAccess tickets,
    ISupportTicketRepository repository,
    IAuditWriter audit,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    private const string ResourceType = "support_ticket";

    public async Task<UseCaseResult<TicketDetailDto>> OpenAsync(OpenTicketCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var decision = access.CanInTenant(Permissions.SupportTicketsCreate);
        if (!decision.Allowed)
        {
            await audit.WriteAsync(new AuditEntry("support.ticket_open", AuditOutcomes.Denied, context.TenantId, context.UserId, Reason: decision.Reason), cancellationToken);
            return AccessControl.ToError(decision, context);
        }

        var validation = await openValidator.ValidateAsync(command, cancellationToken);
        if (!validation.IsValid)
        {
            return UseCaseResult<TicketDetailDto>.Invalid(validation.ToError());
        }

        var category = FilterParsing.ParseEnum<TicketCategory>(command.Category, "category");
        if (category.IsFailure)
        {
            return category.Error;
        }

        var priority = FilterParsing.ParseEnum<TicketPriority>(command.Priority, "priority");
        if (priority.IsFailure)
        {
            return priority.Error;
        }

        var area = FilterParsing.ParseEnum<TicketArea>(command.Area, "area");
        if (area.IsFailure)
        {
            return area.Error;
        }

        var opened = SupportTicket.Open(
            Guid.CreateVersion7(),
            context.TenantId!.Value,
            context.UserId!.Value,
            command.Subject,
            category.Value ?? TicketCategory.Question,
            priority.Value ?? TicketPriority.Normal,
            area.Value ?? TicketArea.General,
            command.ResourceId,
            command.Message,
            clock.GetUtcNow());
        if (opened.IsFailure)
        {
            return opened.Error;
        }

        var ticket = opened.Value;
        repository.Add(ticket);
        await unitOfWork.TrySaveChangesAsync(cancellationToken);
        await AuditAsync("support.ticket_open", ticket, cancellationToken);

        return await DetailAsync(ticket, tickets.RoleFor(ticket) ?? TicketAuthorRole.Requester, cancellationToken);
    }

    public async Task<UseCaseResult<TicketDetailDto>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var (ticket, role, error) = await LoadAsync(id, cancellationToken);
        if (error is not null)
        {
            return error;
        }

        if (IsCrossTenant(ticket!))
        {
            await AuditAsync("support.ticket_read", ticket!, cancellationToken, "acesso de suporte da plataforma");
        }

        return await DetailAsync(ticket!, role!.Value, cancellationToken);
    }

    public async Task<UseCaseResult<PagedResult<TicketSummaryDto>>> ListAsync(
        int? page, int? pageSize, string? sort, string? search, TicketListFilters filters, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filters);

        var scopeError = CheckCanList(filters.TenantId);
        if (scopeError is not null)
        {
            return scopeError;
        }

        var request = PageRequest.Create(page, pageSize, sort, search, TicketSorting.Options);
        if (request.IsFailure)
        {
            return request.Error;
        }

        var query = BuildQuery(request.Value, filters);
        if (query.IsFailure)
        {
            return query.Error;
        }

        var result = await repository.ListAsync(query.Value, tickets.Visibility(filters.TenantId), cancellationToken);
        var names = await repository.GetDisplayNamesAsync(
            result.Items.SelectMany(t => t.AssigneeUserId is { } a ? new[] { t.RequesterUserId, a } : [t.RequesterUserId]).ToHashSet(),
            cancellationToken);

        return UseCaseResult<PagedResult<TicketSummaryDto>>.Success(result.Map(t => TicketSummaryDto.From(t, names)));
    }

    /// <summary>Contagem por estado no mesmo âmbito da listagem (para painéis e separadores no frontend).</summary>
    public async Task<UseCaseResult<TicketStatusCountsDto>> CountAsync(Guid? tenantId, CancellationToken cancellationToken)
    {
        var scopeError = CheckCanList(tenantId);
        if (scopeError is not null)
        {
            return scopeError;
        }

        var counts = await repository.CountByStatusAsync(tickets.Visibility(tenantId), cancellationToken);
        var byStatus = Enum.GetValues<TicketStatus>().ToDictionary(s => s.ToString(), s => counts.GetValueOrDefault(s), StringComparer.Ordinal);
        return UseCaseResult<TicketStatusCountsDto>.Success(new TicketStatusCountsDto(byStatus.Values.Sum(), byStatus));
    }

    public async Task<UseCaseResult<TicketMessageDto>> AddMessageAsync(AddTicketMessageCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var (ticket, role, error) = await LoadAsync(command.TicketId, cancellationToken);
        if (error is not null)
        {
            return error;
        }

        var added = ticket!.AddMessage(context.UserId!.Value, role!.Value, command.Body, command.Internal, clock.GetUtcNow());
        if (added.IsFailure)
        {
            return added.Error;
        }

        await unitOfWork.TrySaveChangesAsync(cancellationToken);
        await AuditAsync(command.Internal ? "support.ticket_internal_note" : "support.ticket_reply", ticket, cancellationToken);

        var names = await repository.GetDisplayNamesAsync([context.UserId!.Value], cancellationToken);
        return UseCaseResult<TicketMessageDto>.Success(TicketMessageDto.From(added.Value, names));
    }

    public async Task<UseCaseResult<TicketDetailDto>> ChangeStatusAsync(Guid id, string? status, CancellationToken cancellationToken)
    {
        var target = ParseRequired<TicketStatus>(status, "status");
        if (target.IsFailure)
        {
            return target.Error;
        }

        return await MutateAsync(id, agentOnly: false, "support.ticket_status", (t, role, now) => t.ChangeStatus(target.Value, role, now), cancellationToken);
    }

    public async Task<UseCaseResult<TicketDetailDto>> ChangePriorityAsync(Guid id, string? priority, CancellationToken cancellationToken)
    {
        var target = ParseRequired<TicketPriority>(priority, "priority");
        if (target.IsFailure)
        {
            return target.Error;
        }

        return await MutateAsync(id, agentOnly: true, "support.ticket_priority", (t, _, _) => t.ChangePriority(target.Value), cancellationToken);
    }

    /// <summary>Atribui o ticket a um agente; <paramref name="assigneeUserId"/> nulo retira a atribuição.</summary>
    public Task<UseCaseResult<TicketDetailDto>> AssignAsync(Guid id, Guid? assigneeUserId, CancellationToken cancellationToken) =>
        MutateAsync(id, agentOnly: true, "support.ticket_assign", (t, _, now) => t.Assign(assigneeUserId, now), cancellationToken);

    private async Task<UseCaseResult<TicketDetailDto>> MutateAsync(
        Guid id,
        bool agentOnly,
        string auditAction,
        Func<SupportTicket, TicketAuthorRole, DateTimeOffset, Result> change,
        CancellationToken cancellationToken)
    {
        var (ticket, role, error) = await LoadAsync(id, cancellationToken);
        if (error is not null)
        {
            return error;
        }

        if (agentOnly && role != TicketAuthorRole.Agent)
        {
            await audit.WriteAsync(new AuditEntry(auditAction, AuditOutcomes.Denied, ticket!.TenantId, context.UserId, ResourceType, ticket.Id, "só agentes"), cancellationToken);
            return AccessErrors.Forbidden;
        }

        var result = change(ticket!, role!.Value, clock.GetUtcNow());
        if (result.IsFailure)
        {
            return result.Error;
        }

        await unitOfWork.TrySaveChangesAsync(cancellationToken);
        await AuditAsync(auditAction, ticket!, cancellationToken);
        return await DetailAsync(ticket!, role.Value, cancellationToken);
    }

    private async Task<(SupportTicket? Ticket, TicketAuthorRole? Role, Error? Error)> LoadAsync(Guid id, CancellationToken cancellationToken)
    {
        if (!context.IsAuthenticated)
        {
            return (null, null, AccessErrors.Unauthenticated);
        }

        if (context.TenantId is null && !tickets.IsPlatformAgent)
        {
            return (null, null, AccessErrors.TenantRequired);
        }

        var ticket = await repository.GetAsync(id, crossTenant: tickets.IsPlatformAgent, cancellationToken);
        var role = ticket is null ? null : tickets.RoleFor(ticket);
        return role is null ? (null, null, SupportTicketErrors.NotFound) : (ticket, role, null);
    }

    private Error? CheckCanList(Guid? tenantFilter)
    {
        if (!context.IsAuthenticated)
        {
            return AccessErrors.Unauthenticated;
        }

        if (tickets.IsPlatformAgent)
        {
            return null;
        }

        if (context.TenantId is null)
        {
            return AccessErrors.TenantRequired;
        }

        // O filtro por tenant só faz sentido para a plataforma; aqui só pode ser o próprio tenant.
        return tenantFilter is { } t && t != context.TenantId ? AccessErrors.Forbidden : null;
    }

    private Result<TicketListQuery> BuildQuery(PageRequest page, TicketListFilters f)
    {
        var statuses = new List<TicketStatus>();
        foreach (var raw in (f.Status ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parsed = FilterParsing.ParseEnum<TicketStatus>(raw, "status");
            if (parsed.IsFailure)
            {
                return parsed.Error;
            }

            statuses.Add(parsed.Value!.Value);
        }

        var priority = FilterParsing.ParseEnum<TicketPriority>(f.Priority, "priority");
        if (priority.IsFailure)
        {
            return priority.Error;
        }

        var category = FilterParsing.ParseEnum<TicketCategory>(f.Category, "category");
        if (category.IsFailure)
        {
            return category.Error;
        }

        var area = FilterParsing.ParseEnum<TicketArea>(f.Area, "area");
        if (area.IsFailure)
        {
            return area.Error;
        }

        if (f.CreatedFrom is { } from && f.CreatedTo is { } to && from > to)
        {
            return Error.Validation("FILTER.INVALID", "createdFrom tem de ser anterior a createdTo.");
        }

        var me = context.UserId!.Value;
        return new TicketListQuery(
            page,
            statuses,
            priority.Value,
            category.Value,
            area.Value,
            f.AssignedToMe == true ? me : f.AssigneeUserId,
            f.Assigned,
            f.Mine == true ? me : f.RequesterUserId,
            f.ResourceId,
            f.CreatedFrom,
            f.CreatedTo);
    }

    private async Task<UseCaseResult<TicketDetailDto>> DetailAsync(SupportTicket ticket, TicketAuthorRole role, CancellationToken cancellationToken)
    {
        var messages = ticket.Messages
            .Where(m => role == TicketAuthorRole.Agent || !m.IsInternal)
            .OrderBy(m => m.CreatedAt)
            .ThenBy(m => m.Id)
            .ToList();

        var userIds = messages.Select(m => m.AuthorUserId).Append(ticket.RequesterUserId).ToHashSet();
        if (ticket.AssigneeUserId is { } assignee)
        {
            userIds.Add(assignee);
        }

        var names = await repository.GetDisplayNamesAsync(userIds, cancellationToken);
        return UseCaseResult<TicketDetailDto>.Success(new TicketDetailDto(
            TicketSummaryDto.From(ticket, names),
            role.ToString(),
            AllowedStatuses(ticket, role),
            messages.Select(m => TicketMessageDto.From(m, names)).ToList()));
    }

    private static List<string> AllowedStatuses(SupportTicket ticket, TicketAuthorRole role)
    {
        if (ticket.Status == TicketStatus.Closed)
        {
            return [];
        }

        if (role == TicketAuthorRole.Agent)
        {
            return Enum.GetValues<TicketStatus>().Where(s => s != ticket.Status).Select(s => s.ToString()).ToList();
        }

        var allowed = new List<string>();
        if (ticket.Status == TicketStatus.Resolved)
        {
            allowed.Add(nameof(TicketStatus.Open));
        }

        allowed.Add(nameof(TicketStatus.Closed));
        return allowed;
    }

    private bool IsCrossTenant(SupportTicket ticket) => tickets.IsPlatformAgent && ticket.TenantId != context.TenantId;

    private Task AuditAsync(string action, SupportTicket ticket, CancellationToken cancellationToken, string? reason = null) =>
        audit.WriteAsync(
            new AuditEntry(action, AuditOutcomes.Success, ticket.TenantId, context.UserId, ResourceType, ticket.Id, reason ?? (IsCrossTenant(ticket) ? "acesso de suporte da plataforma" : null)),
            cancellationToken);

    private static Result<TEnum> ParseRequired<TEnum>(string? value, string parameter)
        where TEnum : struct, Enum
    {
        var parsed = FilterParsing.ParseEnum<TEnum>(value, parameter);
        if (parsed.IsFailure)
        {
            return parsed.Error;
        }

        return parsed.Value is { } v
            ? v
            : Error.Validation("FILTER.INVALID", $"O campo {parameter} é obrigatório. Valores permitidos: {string.Join(", ", Enum.GetNames<TEnum>())}.");
    }
}
