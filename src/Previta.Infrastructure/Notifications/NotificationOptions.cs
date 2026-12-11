namespace Previta.Infrastructure.Notifications;

/// <summary>
/// Que adaptador de notificações usar. Secção de configuração <c>Notifications</c>.
/// </summary>
public sealed class NotificationOptions
{
    public const string SectionName = "Notifications";

    /// <summary>
    /// <c>None</c> (por omissão: nada é enviado) ou <c>Provision</c>.
    /// </summary>
    public NotificationProvider Provider { get; set; } = NotificationProvider.None;
}

public enum NotificationProvider
{
    None,
    Provision,
}
