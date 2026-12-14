namespace Previta.Application.Notifications.Ports;

/// <summary>
/// Confirmação de que o gateway aceitou a notificação.
/// </summary>
/// <param name="ProviderNotificationId">Identificador da notificação no gateway, para consultar ou cancelar.</param>
/// <param name="Status">Estado inicial (normalmente <see cref="NotificationDeliveryStatus.Queued"/> ou <see cref="NotificationDeliveryStatus.Scheduled"/>).</param>
public sealed record NotificationReceipt(string ProviderNotificationId, NotificationDeliveryStatus Status);
