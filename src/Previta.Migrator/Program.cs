using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Previta.Infrastructure;
using Previta.Infrastructure.Persistence;
using Serilog;
using Serilog.Formatting.Compact;

// Job one-shot: aplica as migrations e termina (ADR-015). Código de saída diferente de 0 bloqueia o deploy.
var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddSerilog((services, logger) => logger
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.WithProperty("Application", "previta-migrator")
    .WriteTo.Console(new RenderedCompactJsonFormatter()));

builder.Services.AddInfrastructure(builder.Configuration);

using var host = builder.Build();
using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(10));

try
{
    await using var scope = host.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<DatabaseMigrator>().MigrateAsync(cts.Token);
    return 0;
}
#pragma warning disable CA1031 // O migrator tem de devolver código de saída em qualquer falha.
catch (Exception ex)
#pragma warning restore CA1031
{
    var logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Previta.Migrator");
    MigratorLog.Failed(logger, ex);
    return 1;
}

internal static partial class MigratorLog
{
    [LoggerMessage(Level = LogLevel.Critical, Message = "Falha ao aplicar migrations")]
    public static partial void Failed(Microsoft.Extensions.Logging.ILogger logger, Exception exception);
}
