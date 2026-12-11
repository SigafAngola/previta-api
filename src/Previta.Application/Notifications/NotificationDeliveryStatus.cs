namespace Previta.Application.Notifications;

/// <summary>
/// Estado de uma notificação no gateway.
/// </summary>
public enum NotificationDeliveryStatus
{
    Unknown,
    Queued,
    Scheduled,
    Pending,
    Processing,
    Sent,
    Failed,
    Canceled,
}
