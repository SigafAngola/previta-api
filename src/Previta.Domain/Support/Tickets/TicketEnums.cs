namespace Previta.Domain.Support.Tickets;

/// <summary>Estado do ticket. Fechado é final; Resolvido pode ser reaberto pelo requerente.</summary>
public enum TicketStatus
{
    Open,
    InProgress,
    WaitingOnRequester,
    Resolved,
    Closed,
}

public enum TicketPriority
{
    Low,
    Normal,
    High,
    Urgent,
}

public enum TicketCategory
{
    Question,
    Problem,
    Incident,
    AccessRequest,
    FeatureRequest,
    Billing,
    Other,
}

/// <summary>
/// Ponto específico do sistema a que o ticket se refere. Indica só o módulo; nunca dá acesso ao recurso referido.
/// </summary>
public enum TicketArea
{
    General,
    Account,
    Platform,
    Organization,
    Workers,
    Providers,
    Scheduling,
    Clinical,
    Safety,
    Compliance,
    Documents,
    Billing,
    Notifications,
    Integrations,
}

/// <summary>Lado de quem escreve a mensagem.</summary>
public enum TicketAuthorRole
{
    Requester,
    Agent,
}
