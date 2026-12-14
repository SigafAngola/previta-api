using Previta.Domain.Common;

namespace Previta.Application.Notifications.Ports;

/// <summary>
/// Erros do envio de notificações. As mensagens não incluem destinatário nem conteúdo.
/// </summary>
public static class NotificationErrors
{
    public static readonly Error InvalidRequest = Error.Validation(
        "NOTIFICATIONS.INVALID_REQUEST",
        "A notificação precisa de destinatário e de um modelo ou conteúdo.");

    public static readonly Error Rejected = Error.Unprocessable(
        "NOTIFICATIONS.REJECTED",
        "O gateway de notificações recusou o pedido (dados inválidos, canal desactivado pelo destinatário ou estado que não o permite).");

    public static readonly Error NotFound = Error.NotFound(
        "NOTIFICATIONS.NOT_FOUND",
        "A notificação não existe no gateway.");

    public static readonly Error Unavailable = Error.Failure(
        "NOTIFICATIONS.UNAVAILABLE",
        "O gateway de notificações não está disponível. Tente mais tarde.");

    public static readonly Error Misconfigured = Error.Failure(
        "NOTIFICATIONS.MISCONFIGURED",
        "O gateway de notificações recusou as credenciais.");

    public static readonly Error Disabled = Error.Failure(
        "NOTIFICATIONS.DISABLED",
        "O envio de notificações está desactivado nesta instalação.");
}
