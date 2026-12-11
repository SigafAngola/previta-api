using Previta.Domain.Support.Tickets;

namespace Previta.UnitTests.Domain.Support;

public sealed class SupportTicketTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid TenantId = Guid.CreateVersion7();
    private static readonly Guid Requester = Guid.CreateVersion7();
    private static readonly Guid Agent = Guid.CreateVersion7();

    private static SupportTicket NewTicket(TicketArea area = TicketArea.Scheduling) =>
        SupportTicket.Open(Guid.CreateVersion7(), TenantId, Requester, "  Não consigo marcar exame  ", TicketCategory.Problem, TicketPriority.Normal, area, null, " Detalhe ", Now).Value;

    [Fact]
    public void Abrir_cria_ticket_aberto_com_primeira_mensagem_do_requerente()
    {
        var ticket = NewTicket();

        Assert.Equal(TicketStatus.Open, ticket.Status);
        Assert.Equal("Não consigo marcar exame", ticket.Subject);
        var message = Assert.Single(ticket.Messages);
        Assert.Equal(TicketAuthorRole.Requester, message.AuthorRole);
        Assert.Equal("Detalhe", message.Body);
        Assert.False(message.IsInternal);
        Assert.Equal(Now, ticket.LastActivityAt);
        Assert.Contains(ticket.DomainEvents, e => e is SupportTicketOpened);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void Abrir_sem_assunto_falha(string? subject)
    {
        var result = SupportTicket.Open(Guid.CreateVersion7(), TenantId, Requester, subject, TicketCategory.Question, TicketPriority.Low, TicketArea.General, null, "x", Now);

        Assert.Equal("SUPPORT.TICKET.SUBJECT_INVALID", result.Error!.Code);
    }

    [Fact]
    public void Abrir_sem_mensagem_falha()
    {
        var result = SupportTicket.Open(Guid.CreateVersion7(), TenantId, Requester, "Assunto", TicketCategory.Question, TicketPriority.Low, TicketArea.General, null, "", Now);

        Assert.Equal("SUPPORT.TICKET.BODY_INVALID", result.Error!.Code);
    }

    [Fact]
    public void Resposta_publica_do_agente_fica_a_espera_do_requerente_e_marca_primeira_resposta()
    {
        var ticket = NewTicket();
        var later = Now.AddHours(1);

        var result = ticket.AddMessage(Agent, TicketAuthorRole.Agent, "Pode enviar o print?", isInternal: false, later);

        Assert.True(result.IsSuccess);
        Assert.Equal(TicketStatus.WaitingOnRequester, ticket.Status);
        Assert.Equal(later, ticket.FirstResponseAt);
        Assert.Equal(later, ticket.LastActivityAt);
    }

    [Fact]
    public void Nota_interna_nao_muda_estado_nem_actividade()
    {
        var ticket = NewTicket();

        ticket.AddMessage(Agent, TicketAuthorRole.Agent, "Ver com a equipa", isInternal: true, Now.AddHours(1));

        Assert.Equal(TicketStatus.Open, ticket.Status);
        Assert.Null(ticket.FirstResponseAt);
        Assert.Equal(Now, ticket.LastActivityAt);
        Assert.True(ticket.Messages[^1].IsInternal);
    }

    [Fact]
    public void Requerente_nao_pode_escrever_nota_interna()
    {
        var ticket = NewTicket();

        var result = ticket.AddMessage(Requester, TicketAuthorRole.Requester, "x", isInternal: true, Now);

        Assert.Equal("SUPPORT.TICKET.INTERNAL_NOTE_FORBIDDEN", result.Error!.Code);
    }

    [Fact]
    public void Resposta_do_requerente_reabre_ticket_resolvido()
    {
        var ticket = NewTicket();
        ticket.ChangeStatus(TicketStatus.Resolved, TicketAuthorRole.Agent, Now.AddHours(1));
        Assert.NotNull(ticket.ResolvedAt);

        ticket.AddMessage(Requester, TicketAuthorRole.Requester, "Voltou a falhar", isInternal: false, Now.AddHours(2));

        Assert.Equal(TicketStatus.Open, ticket.Status);
        Assert.Null(ticket.ResolvedAt);
    }

    [Fact]
    public void Ticket_fechado_nao_aceita_mensagens_nem_mudancas()
    {
        var ticket = NewTicket();
        ticket.ChangeStatus(TicketStatus.Closed, TicketAuthorRole.Requester, Now.AddHours(1));

        Assert.NotNull(ticket.ClosedAt);
        Assert.Equal("SUPPORT.TICKET.CLOSED", ticket.AddMessage(Agent, TicketAuthorRole.Agent, "x", false, Now).Error!.Code);
        Assert.Equal("SUPPORT.TICKET.CLOSED", ticket.ChangeStatus(TicketStatus.Open, TicketAuthorRole.Agent, Now).Error!.Code);
        Assert.Equal("SUPPORT.TICKET.CLOSED", ticket.Assign(Agent, Now).Error!.Code);
        Assert.Equal("SUPPORT.TICKET.CLOSED", ticket.ChangePriority(TicketPriority.High).Error!.Code);
    }

    [Theory]
    [InlineData(TicketStatus.InProgress)]
    [InlineData(TicketStatus.Resolved)]
    [InlineData(TicketStatus.WaitingOnRequester)]
    public void Requerente_so_pode_fechar_ou_reabrir(TicketStatus target)
    {
        var ticket = NewTicket();

        var result = ticket.ChangeStatus(target, TicketAuthorRole.Requester, Now);

        Assert.Equal("SUPPORT.TICKET.INVALID_TRANSITION", result.Error!.Code);
    }

    [Fact]
    public void Requerente_pode_reabrir_ticket_resolvido()
    {
        var ticket = NewTicket();
        ticket.ChangeStatus(TicketStatus.Resolved, TicketAuthorRole.Agent, Now);

        Assert.True(ticket.ChangeStatus(TicketStatus.Open, TicketAuthorRole.Requester, Now).IsSuccess);
    }

    [Fact]
    public void Mesmo_estado_devolve_conflito()
    {
        var ticket = NewTicket();

        Assert.Equal("SUPPORT.TICKET.SAME_STATUS", ticket.ChangeStatus(TicketStatus.Open, TicketAuthorRole.Agent, Now).Error!.Code);
    }

    [Fact]
    public void Atribuir_passa_ticket_aberto_para_em_curso_e_retirar_mantem_estado()
    {
        var ticket = NewTicket();

        ticket.Assign(Agent, Now);
        Assert.Equal(Agent, ticket.AssigneeUserId);
        Assert.Equal(TicketStatus.InProgress, ticket.Status);

        ticket.Assign(null, Now);
        Assert.Null(ticket.AssigneeUserId);
        Assert.Equal(TicketStatus.InProgress, ticket.Status);
    }
}
