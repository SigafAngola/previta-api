using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Previta.Infrastructure.Persistence;

namespace Previta.IntegrationTests;

[Collection(PostgresTestGroup.Name)]
public sealed class MigrationTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Migrations_aplicam_numa_base_vazia_e_sao_idempotentes()
    {
        var connectionString = await postgres.CreateEmptyDatabaseAsync();
        await using var factory = new ApiFactory(connectionString);

        await factory.MigrateAsync();
        await factory.MigrateAsync();

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PrevitaDbContext>();
        Assert.Empty(await db.Database.GetPendingMigrationsAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Modelo_nao_tem_alteracoes_por_migrar()
    {
        var connectionString = await postgres.CreateEmptyDatabaseAsync();
        await using var factory = new ApiFactory(connectionString);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PrevitaDbContext>();

        Assert.False(db.Database.HasPendingModelChanges(), "Há alterações ao modelo sem migration. Corra: dotnet ef migrations add <Nome>");
    }

    [Fact]
    public async Task Tabela_de_tenants_existe_no_schema_platform_com_restricoes()
    {
        var connectionString = await postgres.CreateEmptyDatabaseAsync();
        await using var factory = new ApiFactory(connectionString);
        await factory.MigrateAsync();

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT conname FROM pg_constraint c
            JOIN pg_class t ON t.oid = c.conrelid
            JOIN pg_namespace n ON n.oid = t.relnamespace
            WHERE n.nspname = 'platform' AND t.relname = 'tenants'
            ORDER BY conname
            """;
        var constraints = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            constraints.Add(reader.GetString(0));
        }

        Assert.Contains("pk_tenants", constraints);
        Assert.Contains("ck_tenants_code_format", constraints);
    }

    [Fact]
    public async Task Base_de_dados_rejeita_codigo_de_tenant_invalido_mesmo_com_sql_directo()
    {
        var connectionString = await postgres.CreateEmptyDatabaseAsync();
        await using var factory = new ApiFactory(connectionString);
        await factory.MigrateAsync();

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO platform.tenants (id, name, code, status, created_at, updated_at, version)
            VALUES (gen_random_uuid(), 'X', 'Código Inválido', 'Active', now(), now(), 1)
            """;

        var ex = await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken));
        Assert.Equal(PostgresErrorCodes.CheckViolation, ex.SqlState);
    }
}
