using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Previta.Infrastructure.Persistence;

/// <summary>
/// Aplica as migrations pendentes. Corre num job dedicado antes do deploy, nunca no arranque da API (ADR-015).
/// </summary>
public sealed partial class DatabaseMigrator(PrevitaDbContext db, ILogger<DatabaseMigrator> logger)
{
    public async Task MigrateAsync(CancellationToken cancellationToken)
    {
        var pending = (await db.Database.GetPendingMigrationsAsync(cancellationToken)).ToList();
        LogPending(logger, pending.Count);

        foreach (var migration in pending)
        {
            LogMigration(logger, migration);
        }

        await db.Database.MigrateAsync(cancellationToken);
        LogDone(logger);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Migrations pendentes: {Count}")]
    private static partial void LogPending(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Information, Message = "A aplicar migration {Migration}")]
    private static partial void LogMigration(ILogger logger, string migration);

    [LoggerMessage(Level = LogLevel.Information, Message = "Base de dados actualizada")]
    private static partial void LogDone(ILogger logger);
}
