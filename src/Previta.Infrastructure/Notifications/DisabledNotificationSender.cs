using Microsoft.Extensions.Logging;
using Previta.Application.Notifications.Ports;
using Previta.Domain.Common;

namespace Previta.Infrastructure.Notifications;

/// <summary>
/// Adaptador usado quando <c>Notifications:Provider</c> é <c>None</c>: não envia nada e devolve
/// <see cref="NotificationErrors.Disabled"/>, para que quem chama não assuma que houve entrega.
/// </summary>
internal sealed partial class DisabledNotificationSender(ILogger<DisabledNotificationSender> logger) : INotificationSender
{
    public Task<Result<NotificationReceipt>> SendAsync(NotificationRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        LogSkipped(logger, request.Channel);
        return Task.FromResult(Result.Failure<NotificationReceipt>(NotificationErrors.Disabled));
    }

    public Task<Result<NotificationStatusInfo>> GetStatusAsync(string providerNotificationId, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Failure<NotificationStatusInfo>(NotificationErrors.Disabled));

    public Task<Result> CancelAsync(string providerNotificationId, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Failure(NotificationErrors.Disabled));

    [LoggerMessage(Level = LogLevel.Information, Message = "Notificação {Channel} não enviada: gateway de notificações desactivado.")]
    private static partial void LogSkipped(ILogger logger, NotificationChannel channel);
}
