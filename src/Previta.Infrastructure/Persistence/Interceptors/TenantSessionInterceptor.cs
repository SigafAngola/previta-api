using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using Previta.Application.Security;

namespace Previta.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Define <c>app.tenant_id</c> na sessão PostgreSQL sempre que uma ligação abre, para as políticas de RLS.
/// É definido em todas as aberturas (vazio quando não há tenant), por isso uma ligação reutilizada do pool
/// nunca herda o tenant de outro pedido; o Npgsql também faz reset ao estado da sessão ao devolver ao pool.
/// </summary>
internal sealed class TenantSessionInterceptor(ITenantContext tenantContext) : DbConnectionInterceptor
{
    public const string SettingName = "app.tenant_id";

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        using var command = CreateCommand(connection);
        command.ExecuteNonQuery();
    }

    public override async Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        await using var command = CreateCommand(connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private NpgsqlCommand CreateCommand(DbConnection connection)
    {
        var command = ((NpgsqlConnection)connection).CreateCommand();
        command.CommandText = $"SELECT set_config('{SettingName}', @tenant, false)";
        command.Parameters.AddWithValue("tenant", tenantContext.TenantId?.ToString() ?? string.Empty);
        return command;
    }
}
