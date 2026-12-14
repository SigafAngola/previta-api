using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Previta.Application.Notifications.Ports;
using Previta.Domain.Common;
using Previta.Infrastructure.Notifications;

namespace Previta.IntegrationTests.Notifications;

/// <summary>
/// Adaptador do gateway Provision contra um servidor HTTP simulado (sem rede).
/// </summary>
public sealed class ProvisionNotificationSenderTests
{
    // Valor fictício: a chave real nunca entra no repositório.
    internal const string FakeApiKey = "chave-de-teste-nao-real";
    internal const string Recipient = "trabalhador@example.ao";
    internal static readonly DateTimeOffset Now = new(2026, 12, 11, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Envio_imediato_usa_notifications_send_com_a_chave_no_header()
    {
        var handler = new StubHandler(HttpStatusCode.Created, """{"id":"n-1","status":"queued","jobId":"job_1"}""");
        var sender = BuildSender(handler, out _);

        var result = await sender.SendAsync(
            new NotificationRequest(NotificationChannel.Email, Recipient, TemplateId: "tpl-1", Variables: new Dictionary<string, string> { ["data"] = "12/01" }),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(new NotificationReceipt("n-1", NotificationDeliveryStatus.Queued), result.Value);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("https://gateway.test/notifications/send", request.Uri);
        Assert.Equal(FakeApiKey, request.ApiKey);

        using var json = JsonDocument.Parse(request.Body!);
        Assert.Equal(Recipient, json.RootElement.GetProperty("recipient").GetString());
        Assert.Equal("EMAIL", json.RootElement.GetProperty("channel").GetString());
        Assert.Equal("tpl-1", json.RootElement.GetProperty("templateId").GetString());
        Assert.Equal("12/01", json.RootElement.GetProperty("variables").GetProperty("data").GetString());
        Assert.False(json.RootElement.TryGetProperty("content", out _));
        Assert.False(json.RootElement.TryGetProperty("scheduledAt", out _));
    }

    [Fact]
    public async Task Envio_futuro_usa_notifications_schedule_em_UTC()
    {
        var handler = new StubHandler(HttpStatusCode.Created, """{"id":"n-2","status":"scheduled","scheduledAt":"2026-12-12T07:00:00.000Z","jobId":"job_2"}""");
        var sender = BuildSender(handler, out _);
        var luanda = new DateTimeOffset(2026, 12, 12, 8, 0, 0, TimeSpan.FromHours(1));

        var result = await sender.SendAsync(
            new NotificationRequest(NotificationChannel.InApp, "user-1", Content: "Tem um exame agendado.", ScheduledAt: luanda),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(NotificationDeliveryStatus.Scheduled, result.Value.Status);
        var request = Assert.Single(handler.Requests);
        Assert.Equal("https://gateway.test/notifications/schedule", request.Uri);
        using var json = JsonDocument.Parse(request.Body!);
        Assert.Equal("IN_APP", json.RootElement.GetProperty("channel").GetString());
        Assert.Equal("2026-12-12T07:00:00.000Z", json.RootElement.GetProperty("scheduledAt").GetString());
    }

    [Fact]
    public async Task Data_no_passado_envia_ja()
    {
        var handler = new StubHandler(HttpStatusCode.Created, """{"id":"n-3","status":"queued"}""");
        var sender = BuildSender(handler, out _);

        await sender.SendAsync(
            new NotificationRequest(NotificationChannel.Sms, "+244923000000", Content: "Aviso", ScheduledAt: Now.AddMinutes(-1)),
            TestContext.Current.CancellationToken);

        Assert.Equal("https://gateway.test/notifications/send", Assert.Single(handler.Requests).Uri);
    }

    [Fact]
    public async Task Pedido_sem_modelo_nem_conteudo_nao_chega_ao_gateway()
    {
        var handler = new StubHandler(HttpStatusCode.Created, "{}");
        var sender = BuildSender(handler, out _);

        var result = await sender.SendAsync(new NotificationRequest(NotificationChannel.Email, Recipient), TestContext.Current.CancellationToken);

        Assert.Equal(NotificationErrors.InvalidRequest, result.Error);
        Assert.Empty(handler.Requests);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, "NOTIFICATIONS.REJECTED")]
    [InlineData(HttpStatusCode.Unauthorized, "NOTIFICATIONS.MISCONFIGURED")]
    [InlineData(HttpStatusCode.Forbidden, "NOTIFICATIONS.MISCONFIGURED")]
    [InlineData(HttpStatusCode.TooManyRequests, "NOTIFICATIONS.UNAVAILABLE")]
    [InlineData(HttpStatusCode.InternalServerError, "NOTIFICATIONS.UNAVAILABLE")]
    [InlineData(HttpStatusCode.BadGateway, "NOTIFICATIONS.UNAVAILABLE")]
    public async Task Respostas_de_erro_viram_erros_estaveis_sem_dados_pessoais_nos_logs(HttpStatusCode status, string code)
    {
        var handler = new StubHandler(status, $$"""{"statusCode":{{(int)status}},"message":"{{Recipient}} desactivou o canal","error":"x"}""");
        var sender = BuildSender(handler, out var logs);

        var result = await sender.SendAsync(
            new NotificationRequest(NotificationChannel.Email, Recipient, Content: "Aviso neutro"), TestContext.Current.CancellationToken);

        Assert.Equal(code, result.Error!.Code);
        Assert.DoesNotContain(Recipient, result.Error.Message, StringComparison.Ordinal);
        Assert.NotEmpty(logs.Messages);
        Assert.DoesNotContain(logs.Messages, m => m.Contains(Recipient, StringComparison.Ordinal));
        Assert.DoesNotContain(logs.Messages, m => m.Contains(FakeApiKey, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Falha_de_rede_e_timeout_ficam_indisponivel()
    {
        var network = BuildSender(new StubHandler(_ => throw new HttpRequestException("ligação recusada")), out _);
        var timeout = BuildSender(new StubHandler(_ => throw new TaskCanceledException("timeout")), out _);
        var request = new NotificationRequest(NotificationChannel.Email, Recipient, Content: "Aviso");

        Assert.Equal(NotificationErrors.Unavailable, (await network.SendAsync(request, TestContext.Current.CancellationToken)).Error);
        Assert.Equal(NotificationErrors.Unavailable, (await timeout.SendAsync(request, TestContext.Current.CancellationToken)).Error);
    }

    [Fact]
    public async Task Resposta_sem_json_valido_fica_indisponivel()
    {
        var sender = BuildSender(new StubHandler(HttpStatusCode.Created, "<html>proxy</html>"), out _);

        var result = await sender.SendAsync(
            new NotificationRequest(NotificationChannel.Email, Recipient, Content: "Aviso"), TestContext.Current.CancellationToken);

        Assert.Equal(NotificationErrors.Unavailable, result.Error);
    }

    [Fact]
    public async Task Estado_e_lido_sem_destinatario_nem_conteudo()
    {
        var handler = new StubHandler(HttpStatusCode.OK, $$"""
            {"id":"n-1","recipient":"{{Recipient}}","channel":"WHATSAPP","status":"SENT","scheduledAt":null,
             "sentAt":"2026-12-11T10:05:00.000Z","payload":{"content":"x"},"error":null,"jobId":"job_1","template":null,
             "createdAt":"2026-12-11T10:00:00.000Z","updatedAt":"2026-12-11T10:05:00.000Z"}
            """);
        var sender = BuildSender(handler, out _);

        var result = await sender.GetStatusAsync("n-1", TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            new NotificationStatusInfo("n-1", NotificationChannel.WhatsApp, NotificationDeliveryStatus.Sent, null, new DateTimeOffset(2026, 12, 11, 10, 5, 0, TimeSpan.Zero)),
            result.Value);
        Assert.Equal("https://gateway.test/notifications/n-1", Assert.Single(handler.Requests).Uri);
    }

    [Fact]
    public async Task Estado_de_notificacao_inexistente_e_not_found()
    {
        var sender = BuildSender(new StubHandler(HttpStatusCode.NotFound, """{"statusCode":404,"message":"Notificação não encontrada","error":"Not Found"}"""), out _);

        var result = await sender.GetStatusAsync("n-x", TestContext.Current.CancellationToken);

        Assert.Equal(NotificationErrors.NotFound, result.Error);
    }

    [Fact]
    public async Task Cancelar_usa_put_e_trata_notificacao_ja_enviada_como_recusa()
    {
        var ok = new StubHandler(HttpStatusCode.OK, """{"id":"n-1","status":"CANCELED","canceledAt":"2026-12-11T10:00:00.000Z","message":"ok"}""");
        var alreadySent = new StubHandler(HttpStatusCode.BadRequest, """{"statusCode":400,"message":"já enviada","error":"Bad Request"}""");

        var cancelled = await BuildSender(ok, out _).CancelAsync("n-1", TestContext.Current.CancellationToken);
        var refused = await BuildSender(alreadySent, out _).CancelAsync("n-1", TestContext.Current.CancellationToken);

        Assert.True(cancelled.IsSuccess);
        Assert.Equal(HttpMethod.Put, ok.Requests.Single().Method);
        Assert.Equal("https://gateway.test/notifications/n-1/cancel", ok.Requests.Single().Uri);
        Assert.Equal(NotificationErrors.Rejected, refused.Error);
    }

    [Theory]
    [InlineData("PENDING", NotificationDeliveryStatus.Pending)]
    [InlineData("processing", NotificationDeliveryStatus.Processing)]
    [InlineData("FAILED", NotificationDeliveryStatus.Failed)]
    [InlineData("CANCELLED", NotificationDeliveryStatus.Canceled)]
    [InlineData("3", NotificationDeliveryStatus.Unknown)]
    [InlineData("OUTRO", NotificationDeliveryStatus.Unknown)]
    [InlineData(null, NotificationDeliveryStatus.Unknown)]
    public void Estados_do_gateway_sao_mapeados(string? wire, NotificationDeliveryStatus expected) =>
        Assert.Equal(expected, ProvisionNotificationSender.ParseStatus(wire));

    [Fact]
    public async Task Sem_provider_configurado_nada_e_enviado()
    {
        using var provider = BuildProvider(new Dictionary<string, string?>());
        var sender = provider.GetRequiredService<INotificationSender>();

        var result = await sender.SendAsync(
            new NotificationRequest(NotificationChannel.Email, Recipient, Content: "Aviso"), TestContext.Current.CancellationToken);

        Assert.IsType<DisabledNotificationSender>(sender);
        Assert.Equal(NotificationErrors.Disabled, result.Error);
    }

    [Fact]
    public void Provider_Provision_sem_chave_falha_a_validacao()
    {
        using var provider = BuildProvider(new Dictionary<string, string?> { ["Notifications:Provider"] = "Provision" });

        var ex = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IOptions<ProvisionNotificationOptions>>().Value);
        Assert.Contains("ApiKey", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Provider_Provision_recusa_url_sem_https()
    {
        using var provider = BuildProvider(new Dictionary<string, string?>
        {
            ["Notifications:Provider"] = "Provision",
            ["Notifications:Provision:ApiKey"] = FakeApiKey,
            ["Notifications:Provision:BaseUrl"] = "http://gateway.test/",
        });

        Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IOptions<ProvisionNotificationOptions>>().Value);
    }

    private static INotificationSender BuildSender(StubHandler handler, out CapturingLoggerProvider logs)
    {
        logs = new CapturingLoggerProvider();
        var provider = BuildProvider(
            new Dictionary<string, string?>
            {
                ["Notifications:Provider"] = "Provision",
                ["Notifications:Provision:BaseUrl"] = "https://gateway.test",
                ["Notifications:Provision:ApiKey"] = FakeApiKey,
            },
            handler,
            logs);
        return provider.GetRequiredService<INotificationSender>();
    }

    private static ServiceProvider BuildProvider(
        Dictionary<string, string?> settings,
        StubHandler? handler = null,
        CapturingLoggerProvider? logs = null)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddLogging(b =>
        {
            b.SetMinimumLevel(LogLevel.Trace);
            if (logs is not null)
            {
                b.AddProvider(logs);
            }
        });
        services.AddSingleton<TimeProvider>(new FixedTimeProvider(Now));
        services.AddNotifications(configuration);
        if (handler is not null)
        {
            services.AddHttpClient<INotificationSender, ProvisionNotificationSender>()
                .ConfigurePrimaryHttpMessageHandler(() => handler);
        }

        return services.BuildServiceProvider();
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    internal sealed record CapturedRequest(HttpMethod Method, string Uri, string? ApiKey, string? Body);

    internal sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond;

        public StubHandler(HttpStatusCode status, string body)
            : this(_ => new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") })
        {
        }

        public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond)
        {
            _respond = respond;
        }

        public ConcurrentQueue<CapturedRequest> Requests { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            var key = request.Headers.TryGetValues(NotificationsRegistration.ApiKeyHeader, out var values) ? values.Single() : null;
            Requests.Enqueue(new CapturedRequest(request.Method, request.RequestUri!.AbsoluteUri, key, body));
            return _respond(request);
        }
    }

    internal sealed class CapturingLoggerProvider : ILoggerProvider
    {
        public ConcurrentQueue<string> Messages { get; } = new();

        public ILogger CreateLogger(string categoryName) => new CapturingLogger(Messages);

        public void Dispose()
        {
        }

        private sealed class CapturingLogger(ConcurrentQueue<string> messages) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
                messages.Enqueue(formatter(state, exception) + " " + exception);
        }
    }
}
