using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Previta.Application.Notifications.Ports;
using Previta.Domain.Common;

namespace Previta.Infrastructure.Notifications;

/// <summary>
/// Adaptador HTTP para o gateway Provision (https://notification.provision.ao/api-docs).
/// O HttpClient já vem com BaseAddress, header <c>X-API-Key</c> e timeout (ver <see cref="NotificationsRegistration"/>).
/// </summary>
/// <remarks>
/// Sem novas tentativas automáticas: repetir um POST pode duplicar a mensagem. As novas tentativas
/// ficam no Worker, a partir do outbox (ADR-008). Os logs nunca incluem destinatário, conteúdo nem a chave.
/// </remarks>
internal sealed partial class ProvisionNotificationSender(
    HttpClient httpClient,
    TimeProvider timeProvider,
    ILogger<ProvisionNotificationSender> logger) : INotificationSender
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public async Task<Result<NotificationReceipt>> SendAsync(NotificationRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.Recipient)
            || (string.IsNullOrWhiteSpace(request.TemplateId) && string.IsNullOrWhiteSpace(request.Content)))
        {
            return NotificationErrors.InvalidRequest;
        }

        var scheduled = request.ScheduledAt is { } at && at > timeProvider.GetUtcNow();
        var body = new SendBody(
            request.Recipient,
            ToWire(request.Channel),
            NullIfBlank(request.TemplateId),
            request.Variables,
            NullIfBlank(request.Subject),
            NullIfBlank(request.Content),
            scheduled ? request.ScheduledAt!.Value.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", System.Globalization.CultureInfo.InvariantCulture) : null);

        var path = scheduled ? "notifications/schedule" : "notifications/send";
        var outcome = await ExecuteAsync<ReceiptBody>(
            () => httpClient.PostAsJsonAsync(path, body, Json, cancellationToken), "send", cancellationToken).ConfigureAwait(false);
        if (outcome.IsFailure)
        {
            return outcome.Error;
        }

        if (string.IsNullOrWhiteSpace(outcome.Value.Id))
        {
            LogUnexpectedResponse(logger, "send");
            return NotificationErrors.Unavailable;
        }

        var status = ParseStatus(outcome.Value.Status);
        if (status == NotificationDeliveryStatus.Unknown)
        {
            status = scheduled ? NotificationDeliveryStatus.Scheduled : NotificationDeliveryStatus.Queued;
        }

        LogAccepted(logger, request.Channel, outcome.Value.Id, status);
        return new NotificationReceipt(outcome.Value.Id, status);
    }

    public async Task<Result<NotificationStatusInfo>> GetStatusAsync(string providerNotificationId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(providerNotificationId))
        {
            return NotificationErrors.NotFound;
        }

        var outcome = await ExecuteAsync<StatusBody>(
            () => httpClient.GetAsync("notifications/" + Uri.EscapeDataString(providerNotificationId), cancellationToken),
            "status",
            cancellationToken).ConfigureAwait(false);
        if (outcome.IsFailure)
        {
            return outcome.Error;
        }

        var value = outcome.Value;
        return new NotificationStatusInfo(
            value.Id ?? providerNotificationId,
            ParseChannel(value.Channel),
            ParseStatus(value.Status),
            value.ScheduledAt,
            value.SentAt);
    }

    public async Task<Result> CancelAsync(string providerNotificationId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(providerNotificationId))
        {
            return Result.Failure(NotificationErrors.NotFound);
        }

        var outcome = await ExecuteAsync<ReceiptBody>(
            () => httpClient.PutAsync("notifications/" + Uri.EscapeDataString(providerNotificationId) + "/cancel", content: null, cancellationToken),
            "cancel",
            cancellationToken).ConfigureAwait(false);
        return outcome.IsFailure ? Result.Failure(outcome.Error) : Result.Success();
    }

    private async Task<Result<T>> ExecuteAsync<T>(Func<Task<HttpResponseMessage>> call, string operation, CancellationToken cancellationToken)
        where T : class
    {
        HttpResponseMessage response;
        try
        {
            response = await call().ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            LogTransportFailure(logger, operation, ex.GetType().Name);
            return NotificationErrors.Unavailable;
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            LogTransportFailure(logger, operation, "Timeout");
            return NotificationErrors.Unavailable;
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                var error = MapFailure(response.StatusCode);
                LogRejected(logger, operation, (int)response.StatusCode, error.Code);
                return error;
            }

            try
            {
                var body = await response.Content.ReadFromJsonAsync<T>(Json, cancellationToken).ConfigureAwait(false);
                if (body is null)
                {
                    LogUnexpectedResponse(logger, operation);
                    return NotificationErrors.Unavailable;
                }

                return body;
            }
            catch (JsonException)
            {
                LogUnexpectedResponse(logger, operation);
                return NotificationErrors.Unavailable;
            }
        }
    }

    internal static Error MapFailure(HttpStatusCode statusCode) => statusCode switch
    {
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => NotificationErrors.Misconfigured,
        HttpStatusCode.NotFound => NotificationErrors.NotFound,
        HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests => NotificationErrors.Unavailable,
        >= HttpStatusCode.InternalServerError => NotificationErrors.Unavailable,
        _ => NotificationErrors.Rejected,
    };

    internal static string ToWire(NotificationChannel channel) => channel switch
    {
        NotificationChannel.Email => "EMAIL",
        NotificationChannel.Sms => "SMS",
        NotificationChannel.Push => "PUSH",
        NotificationChannel.InApp => "IN_APP",
        NotificationChannel.WhatsApp => "WHATSAPP",
        _ => throw new ArgumentOutOfRangeException(nameof(channel), channel, "Canal desconhecido."),
    };

    internal static NotificationChannel? ParseChannel(string? value) =>
        value is not null && Enum.TryParse<NotificationChannel>(value.Replace("_", string.Empty, StringComparison.Ordinal), ignoreCase: true, out var channel)
            ? channel
            : null;

    internal static NotificationDeliveryStatus ParseStatus(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return NotificationDeliveryStatus.Unknown;
        }

        if (value.Equals("CANCELLED", StringComparison.OrdinalIgnoreCase))
        {
            return NotificationDeliveryStatus.Canceled;
        }

        return Enum.TryParse<NotificationDeliveryStatus>(value, ignoreCase: true, out var status)
            && Enum.IsDefined(status)
            && !int.TryParse(value, System.Globalization.CultureInfo.InvariantCulture, out _)
            ? status
            : NotificationDeliveryStatus.Unknown;
    }

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    [LoggerMessage(Level = LogLevel.Information, Message = "Notificação {Channel} aceite pelo gateway com id {ProviderNotificationId} e estado {Status}.")]
    private static partial void LogAccepted(ILogger logger, NotificationChannel channel, string providerNotificationId, NotificationDeliveryStatus status);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Gateway de notificações respondeu {StatusCode} na operação {Operation} ({ErrorCode}).")]
    private static partial void LogRejected(ILogger logger, string operation, int statusCode, string errorCode);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Gateway de notificações inacessível na operação {Operation}: {Reason}.")]
    private static partial void LogTransportFailure(ILogger logger, string operation, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Resposta inesperada do gateway de notificações na operação {Operation}.")]
    private static partial void LogUnexpectedResponse(ILogger logger, string operation);

    private sealed record SendBody(
        string Recipient,
        string Channel,
        string? TemplateId,
        IReadOnlyDictionary<string, string>? Variables,
        string? Subject,
        string? Content,
        string? ScheduledAt);

    private sealed record ReceiptBody(string? Id, string? Status);

    private sealed record StatusBody(string? Id, string? Channel, string? Status, DateTimeOffset? ScheduledAt, DateTimeOffset? SentAt);
}
