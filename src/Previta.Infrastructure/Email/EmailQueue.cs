using System.Threading.Channels;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Previta.Infrastructure.Email;

/// <summary>
/// Fila em memória entre os casos de uso e o envio. O pedido HTTP não espera pelo SMTP, o que também evita que o tempo
/// de resposta revele se uma conta existe. Emails na fila perdem-se se o processo parar: passam para a outbox
/// transaccional quando ela existir (ver ADR-022).
/// </summary>
internal sealed partial class EmailQueue(ILogger<EmailQueue> logger)
{
    public const int Capacity = 1000;

    private readonly Channel<EmailMessage> _channel = Channel.CreateBounded<EmailMessage>(
        new BoundedChannelOptions(Capacity) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true });

    public ChannelReader<EmailMessage> Reader => _channel.Reader;

    public void Enqueue(EmailMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (!_channel.Writer.TryWrite(message))
        {
            var recipient = EmailMasking.Mask(message.To);
            LogDropped(logger, message.Category, recipient);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Fila de email cheia: email {Category} para {Recipient} descartado.")]
    private static partial void LogDropped(ILogger logger, string category, string recipient);
}

/// <summary>Lê a fila e envia, com até 3 tentativas por email (2 s, 4 s de espera).</summary>
internal sealed partial class EmailDispatcher(EmailQueue queue, IEmailTransport transport, ILogger<EmailDispatcher> logger) : BackgroundService
{
    internal const int MaxAttempts = 3;

    internal TimeSpan RetryBaseDelay { get; init; } = TimeSpan.FromSeconds(2);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var message in queue.Reader.ReadAllAsync(stoppingToken))
        {
            await SendWithRetryAsync(message, stoppingToken);
        }
    }

    internal async Task SendWithRetryAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var recipient = EmailMasking.Mask(message.To);
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            try
            {
                await transport.SendAsync(message, cancellationToken);
                LogSent(logger, message.Category, recipient);
                return;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
#pragma warning disable CA1031 // Uma falha de SMTP não pode parar o processo; fica registada.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                LogFailed(logger, ex, message.Category, recipient, attempt, MaxAttempts);
                if (attempt < MaxAttempts)
                {
                    await Task.Delay(RetryBaseDelay * attempt, cancellationToken);
                }
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Email {Category} enviado para {Recipient}.")]
    private static partial void LogSent(ILogger logger, string category, string recipient);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Falha a enviar email {Category} para {Recipient} (tentativa {Attempt} de {MaxAttempts}).")]
    private static partial void LogFailed(ILogger logger, Exception exception, string category, string recipient, int attempt, int maxAttempts);
}
