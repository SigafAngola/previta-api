using Previta.Domain.Common;

namespace Previta.Domain.Support.Tickets;

public static class SupportTicketErrors
{
    public static readonly Error NotFound =
        Error.NotFound("SUPPORT.TICKET.NOT_FOUND", "O ticket não existe.");

    public static readonly Error SubjectInvalid =
        Error.Validation("SUPPORT.TICKET.SUBJECT_INVALID", $"O assunto é obrigatório e tem no máximo {SupportTicket.SubjectMaxLength} caracteres.");

    public static readonly Error BodyInvalid =
        Error.Validation("SUPPORT.TICKET.BODY_INVALID", $"A mensagem é obrigatória e tem no máximo {TicketMessage.BodyMaxLength} caracteres.");

    public static readonly Error Closed =
        Error.Conflict("SUPPORT.TICKET.CLOSED", "O ticket está fechado e já não aceita alterações.");

    public static readonly Error InvalidTransition =
        Error.Conflict("SUPPORT.TICKET.INVALID_TRANSITION", "A mudança de estado pedida não é permitida.");

    public static readonly Error SameStatus =
        Error.Conflict("SUPPORT.TICKET.SAME_STATUS", "O ticket já está nesse estado.");

    public static readonly Error RequesterCannotAddInternalNote =
        Error.Forbidden("SUPPORT.TICKET.INTERNAL_NOTE_FORBIDDEN", "Só quem gere tickets pode escrever notas internas.");
}
