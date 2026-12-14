using Previta.Application.Security;
using Previta.Application.Support.Tickets.Ports;
using Previta.Domain.Identity;
using Previta.Domain.Support.Tickets;

namespace Previta.Application.Support.Tickets;

/// <summary>
/// Quem pode ver e gerir tickets (RBAC + ABAC):
/// <list type="bullet">
/// <item>Requerente: qualquer membro do tenant vê e responde aos tickets que abriu.</item>
/// <item>Agente do tenant (<c>support.tickets.manage</c>): todos os tickets do tenant activo.</item>
/// <item>Agente de plataforma (<c>support.tickets.manage_all</c>, só equipa PREVITA): tickets de todos os tenants,
/// com cada leitura e alteração registada na auditoria.</item>
/// <item>Tickets da área clínica só aparecem a agentes com <c>support.tickets.clinical_area</c> (o requerente vê sempre os seus).</item>
/// </list>
/// </summary>
public sealed class SupportTicketAccess(ITenantContext context, AccessControl access)
{
    public bool IsAuthenticated => context.IsAuthenticated;

    public bool IsPlatformAgent => access.CanOnPlatform(Permissions.SupportTicketsManageAll).Allowed;

    public bool IsTenantAgent => access.CanInTenant(Permissions.SupportTicketsManage).Allowed;

    public bool IsAgent => IsPlatformAgent || IsTenantAgent;

    public bool CanSeeClinicalArea => context.Permissions.Contains(Permissions.SupportTicketsClinicalArea);

    /// <summary>Papel do utilizador actual neste ticket, ou nulo se não o pode ver.</summary>
    public TicketAuthorRole? RoleFor(SupportTicket ticket)
    {
        ArgumentNullException.ThrowIfNull(ticket);

        if (!context.IsAuthenticated)
        {
            return null;
        }

        var agentForTenant = IsPlatformAgent || (IsTenantAgent && ticket.TenantId == context.TenantId);
        if (agentForTenant && (ticket.Area != TicketArea.Clinical || CanSeeClinicalArea))
        {
            return TicketAuthorRole.Agent;
        }

        return ticket.RequesterUserId == context.UserId && ticket.TenantId == context.TenantId
            ? TicketAuthorRole.Requester
            : null;
    }

    /// <summary>Âmbito de consulta para listagens e contagens do utilizador actual.</summary>
    public TicketVisibility Visibility(Guid? tenantFilter)
    {
        var userId = context.UserId!.Value;

        if (IsPlatformAgent)
        {
            return new TicketVisibility(CrossTenant: true, tenantFilter, RequesterOnly: null, HideClinicalExceptRequester: CanSeeClinicalArea ? null : userId);
        }

        if (IsTenantAgent)
        {
            return new TicketVisibility(CrossTenant: false, null, RequesterOnly: null, HideClinicalExceptRequester: CanSeeClinicalArea ? null : userId);
        }

        return new TicketVisibility(CrossTenant: false, null, RequesterOnly: userId, HideClinicalExceptRequester: null);
    }
}

/// <summary>
/// Restrições de visibilidade aplicadas pelo repositório.
/// <c>CrossTenant</c> só é verdadeiro para agentes de plataforma; os restantes ficam no tenant activo (filtro global + RLS).
/// </summary>
public sealed record TicketVisibility(bool CrossTenant, Guid? TenantFilter, Guid? RequesterOnly, Guid? HideClinicalExceptRequester);
