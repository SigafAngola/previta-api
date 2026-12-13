namespace Previta.Application.Notifications;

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
