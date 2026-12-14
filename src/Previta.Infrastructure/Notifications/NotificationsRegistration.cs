using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Previta.Application.Notifications.Ports;

namespace Previta.Infrastructure.Notifications;

/// <summary>
/// Escolhe o adaptador de <see cref="INotificationSender"/> pela configuração (ADR-018).
/// </summary>
public static class NotificationsRegistration
{
    public const string ApiKeyHeader = "X-API-Key";

    public static IServiceCollection AddNotifications(this IServiceCollection services, IConfiguration configuration)
    {
        var settings = configuration.GetSection(NotificationOptions.SectionName).Get<NotificationOptions>() ?? new NotificationOptions();
        services.AddOptions<NotificationOptions>().Bind(configuration.GetSection(NotificationOptions.SectionName));

        if (settings.Provider != NotificationProvider.Provision)
        {
            services.AddSingleton<INotificationSender, DisabledNotificationSender>();
            return services;
        }

        services.AddOptions<ProvisionNotificationOptions>()
            .Bind(configuration.GetSection(ProvisionNotificationOptions.SectionName))
            .Validate(o => !string.IsNullOrWhiteSpace(o.ApiKey),
                "Notifications:Provision:ApiKey em falta. Defina-a com user-secrets ou com a variável Notifications__Provision__ApiKey.")
            .Validate(o => o.BaseUrl is { IsAbsoluteUri: true, Scheme: "https" },
                "Notifications:Provision:BaseUrl tem de ser um URL https absoluto.")
            .Validate(o => o.TimeoutSeconds is > 0 and <= 120,
                "Notifications:Provision:TimeoutSeconds tem de estar entre 1 e 120.")
            .ValidateOnStart();

        services.AddHttpClient<INotificationSender, ProvisionNotificationSender>((sp, client) =>
        {
            var options = sp.GetRequiredService<IOptions<ProvisionNotificationOptions>>().Value;
            var baseUrl = options.BaseUrl.AbsoluteUri;
            client.BaseAddress = new Uri(baseUrl.EndsWith('/') ? baseUrl : baseUrl + "/");
            client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
            client.DefaultRequestHeaders.Add(ApiKeyHeader, options.ApiKey);
        });

        return services;
    }
}
