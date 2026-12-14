using Microsoft.EntityFrameworkCore;
using Npgsql;
using Previta.Infrastructure.Persistence;

namespace Previta.IntegrationTests;

[Collection(PostgresTestGroup.Name)]
public sealed class MigrationTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Migrations_aplicam_numa_base_vazia_e_sao_idempotentes()
    {
        await using var factory = new ApiFactory(await postgres.CreateEmptyDatabaseAsync());

        await factory.MigrateAsync();
        await factory.MigrateAsync();

        await using var db = factory.CreateAdminDbContext();
        Assert.Empty(await db.Database.GetPendingMigrationsAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Com_migrate_on_startup_a_api_prepara_uma_base_vazia_ao_arrancar()
    {
        await using var factory = new ApiFactory(await postgres.CreateEmptyDatabaseAsync());
        factory.Settings[DatabaseStartup.MigrateOnStartupKey] = "true";
        factory.Settings["ConnectionStrings:" + DatabaseStartup.MigrationsConnectionStringName] = factory.Database.AdminConnectionString;
        factory.Settings["Bootstrap:AdminEmail"] = ApiFactory.AdminEmail;
        factory.Settings["Bootstrap:AdminPassword"] = ApiFactory.AdminPassword;

        // Sem MigrateAsync: é a própria API que aplica as migrations e cria o administrador.
        var client = await factory.LoginAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        var me = await client.GetAsync("/api/v1/auth/me", TestContext.Current.CancellationToken);

        Assert.True(me.IsSuccessStatusCode);
        await using var db = factory.CreateAdminDbContext();
        Assert.Empty(await db.Database.GetPendingMigrationsAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Sem_migrate_on_startup_a_api_nao_mexe_no_schema()
    {
        await using var factory = new ApiFactory(await postgres.CreateEmptyDatabaseAsync());

        using var client = factory.CreateClient();
        await client.GetAsync("/health/live", TestContext.Current.CancellationToken);

        await using var db = factory.CreateAdminDbContext();
        Assert.Empty(await db.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Modelo_nao_tem_alteracoes_por_migrar()
    {
        await using var factory = new ApiFactory(await postgres.CreateEmptyDatabaseAsync());
        await using var db = factory.CreateAdminDbContext();

        Assert.False(db.Database.HasPendingModelChanges(), "Há alterações ao modelo sem migration. Corra: dotnet ef migrations add <Nome>");
    }

    [Fact]
    public async Task Tabela_de_tenants_existe_no_schema_platform_com_restricoes()
    {
        await using var factory = new ApiFactory(await postgres.CreateEmptyDatabaseAsync());
        await factory.MigrateAsync();

        await using var connection = new NpgsqlConnection(factory.Database.AdminConnectionString);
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
        await using var factory = new ApiFactory(await postgres.CreateEmptyDatabaseAsync());
        await factory.MigrateAsync();

        await using var connection = new NpgsqlConnection(factory.Database.AdminConnectionString);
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
