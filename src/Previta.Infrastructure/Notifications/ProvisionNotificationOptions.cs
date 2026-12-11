namespace Previta.Infrastructure.Notifications;

/// <summary>
/// Gateway de notificações Provision. Secção <c>Notifications:Provision</c>.
/// </summary>
/// <remarks>
/// A chave é um segredo: nunca em appsettings nem no repositório. Definir com
/// <c>dotnet user-secrets set "Notifications:Provision:ApiKey" "..."</c> em desenvolvimento,
/// ou com a variável de ambiente <c>Notifications__Provision__ApiKey</c> nos outros ambientes.
/// </remarks>
public sealed class ProvisionNotificationOptions
{
    public const string SectionName = NotificationOptions.SectionName + ":Provision";

    public Uri BaseUrl { get; set; } = new("https://notification.provision.ao/");

    public string ApiKey { get; set; } = string.Empty;

    public int TimeoutSeconds { get; set; } = 15;
}
