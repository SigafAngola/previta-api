namespace Previta.Application.Notifications.Ports;

/// <summary>
/// Estado actual de uma notificação. Não inclui destinatário nem conteúdo, de propósito.
/// </summary>
public sealed record NotificationStatusInfo(
    string ProviderNotificationId,
    NotificationChannel? Channel,
    NotificationDeliveryStatus Status,
    DateTimeOffset? ScheduledAt,
    DateTimeOffset? SentAt);
