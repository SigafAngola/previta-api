using Previta.Domain.Common;

namespace Previta.Application.Notifications.Ports;

/// <summary>
/// Porta para o gateway externo de notificações (ADR-018). Falhas de negócio e de disponibilidade
/// chegam como <see cref="Result"/>; quem chama decide se volta a tentar (o Worker, pelo outbox, ADR-008).
/// </summary>
public interface INotificationSender
{
    /// <summary>
    /// Envia já, ou agenda se <see cref="NotificationRequest.ScheduledAt"/> estiver no futuro.
    /// </summary>
    Task<Result<NotificationReceipt>> SendAsync(NotificationRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Consulta o estado de uma notificação já aceite.
    /// </summary>
    Task<Result<NotificationStatusInfo>> GetStatusAsync(string providerNotificationId, CancellationToken cancellationToken);

    /// <summary>
    /// Cancela uma notificação ainda não enviada.
    /// </summary>
    Task<Result> CancelAsync(string providerNotificationId, CancellationToken cancellationToken);
}
