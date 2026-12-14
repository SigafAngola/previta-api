using Microsoft.EntityFrameworkCore;
using Previta.Application.Clinical.Surveillance.Digest;
using Previta.Application.Security;
using Previta.Domain.Platform.Tenants;
using Previta.Infrastructure.Persistence;

namespace Previta.Worker;

/// <summary>
/// Resumo semanal de exames vencidos e a vencer para o RH. A partir de segunda-feira às 07:00 (hora de Luanda),
/// envia a cada destinatário que ainda não o recebeu nessa semana; se o worker estiver parado, envia quando voltar
/// (ainda na mesma semana). Desliga-se com <c>SurveillanceDigest:Enabled=false</c>.
/// </summary>
internal sealed partial class SurveillanceDigestWorker(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    TimeProvider timeProvider,
    ILogger<SurveillanceDigestWorker> logger) : BackgroundService
{
    public const int SendHour = 7;
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!configuration.GetValue("SurveillanceDigest:Enabled", true))
        {
            LogDisabled(logger);
            return;
        }

        using var timer = new PeriodicTimer(CheckInterval);
        do
        {
            try
            {
                await RunIfDueAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogFailed(logger, ex);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>Já passou a hora de envio desta semana (segunda-feira, 07:00 em Luanda)?</summary>
    public static bool IsDue(DateTimeOffset now)
    {
        var local = now.ToOffset(SendSurveillanceDigests.LuandaOffset);
        var daysSinceMonday = ((int)local.DayOfWeek + 6) % 7;
        return daysSinceMonday > 0 || local.Hour >= SendHour;
    }

    private async Task RunIfDueAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        if (!IsDue(now))
        {
            return;
        }

        await using var rootScope = scopeFactory.CreateAsyncScope();
        var rootDb = rootScope.ServiceProvider.GetRequiredService<PrevitaDbContext>();
        var tenants = await rootDb.Tenants.AsNoTracking()
            .Where(t => t.Status == TenantStatus.Active)
            .Select(t => new { t.Id, t.Name })
            .ToListAsync(cancellationToken);

        var sent = 0;
        foreach (var tenant in tenants)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<RequestContext>().Initialize(
                Guid.Empty,
                Guid.Empty,
                tenant.Id,
                null,
                new HashSet<string>(StringComparer.Ordinal),
                []);
            sent += await scope.ServiceProvider.GetRequiredService<SendSurveillanceDigests>().RunAsync(tenant.Name, now, cancellationToken);
        }

        if (sent > 0)
        {
            LogSent(logger, sent);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Resumos semanais de exames enviados: {Count}")]
    private static partial void LogSent(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Information, Message = "Resumo semanal de exames desligado (SurveillanceDigest:Enabled=false)")]
    private static partial void LogDisabled(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "Falhou o envio dos resumos semanais de exames; tenta de novo daqui a 30 minutos")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
