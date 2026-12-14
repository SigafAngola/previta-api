namespace Previta.Application.Notifications.Ports;

/// <summary>
/// Canal de entrega de uma notificação.
/// </summary>
public enum NotificationChannel
{
    Email,
    Sms,
    Push,
    InApp,
    WhatsApp,
}
