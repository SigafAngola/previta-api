using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Define <c>app.tenant_id</c> na sessão PostgreSQL sempre que uma ligação abre, para as políticas de RLS.
/// É definido em todas as aberturas (vazio quando não há tenant), por isso uma ligação reutilizada do pool
/// nunca herda o tenant de outro pedido; o Npgsql também faz reset ao estado da sessão ao devolver ao pool.
/// </summary>
internal sealed class TenantSessionInterceptor(ITenantContext tenantContext) : DbConnectionInterceptor
{
    public const string SettingName = "app.tenant_id";

    /// <summary>
    /// 'all' só para agentes de suporte da plataforma: as políticas RLS das tabelas <c>support.*</c> deixam-nos ver
    /// tickets de todos os tenants. Nenhuma outra tabela olha para esta variável.
    /// </summary>
    public const string SupportScopeSettingName = "app.support_scope";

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
        command.CommandText = $"SELECT set_config('{SettingName}', @tenant, false), set_config('{SupportScopeSettingName}', @support, false)";
        command.Parameters.AddWithValue("tenant", tenantContext.TenantId?.ToString() ?? string.Empty);
        var platformSupport = tenantContext.PlatformRole is not null && tenantContext.Permissions.Contains(Permissions.SupportTicketsManageAll);
        command.Parameters.AddWithValue("support", platformSupport ? "all" : string.Empty);
        return command;
    }
}
