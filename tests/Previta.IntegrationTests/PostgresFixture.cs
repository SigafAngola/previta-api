using Npgsql;
using Testcontainers.PostgreSql;

namespace Previta.IntegrationTests;

/// <summary>
/// PostgreSQL real para os testes. Por omissão arranca um contentor (Testcontainers).
/// Se PREVITA_TEST_POSTGRES tiver uma connection string de administração (superutilizador), usa esse servidor.
/// Cada teste pede uma base de dados nova e vazia. A API liga-se com um utilizador sem privilégios
/// (membro de previta_app), como em produção, para que o RLS seja realmente aplicado.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    public const string EnvironmentVariable = "PREVITA_TEST_POSTGRES";
    public const string AppLogin = "previta_api_test";
    public const string AppPassword = "previta_api_test_pw";

    private PostgreSqlContainer? _container;
    private string _adminConnectionString = string.Empty;

    public async ValueTask InitializeAsync()
    {
        var external = Environment.GetEnvironmentVariable(EnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(external))
        {
            _adminConnectionString = external;
        }
        else
        {
            _container = new PostgreSqlBuilder("postgres:17-alpine").Build();
            await _container.StartAsync();
            _adminConnectionString = _container.GetConnectionString();
        }

        await ExecuteAsync(_adminConnectionString, $"""
            DO $$
            BEGIN
                IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'previta_app') THEN
                    CREATE ROLE previta_app NOLOGIN;
                END IF;
                IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = '{AppLogin}') THEN
                    CREATE ROLE {AppLogin} LOGIN PASSWORD '{AppPassword}' NOSUPERUSER NOBYPASSRLS;
                END IF;
            END
            $$;
            GRANT previta_app TO {AppLogin};
            """);
    }

    /// <summary>Cria uma base vazia e devolve as connection strings de administração (migrations) e da aplicação.</summary>
    public async Task<TestDatabase> CreateEmptyDatabaseAsync()
    {
        var name = "previta_test_" + Guid.CreateVersion7().ToString("N");
        await ExecuteAsync(_adminConnectionString, $"CREATE DATABASE \"{name}\"");

        var admin = new NpgsqlConnectionStringBuilder(_adminConnectionString) { Database = name, Pooling = false }.ConnectionString;
        var app = new NpgsqlConnectionStringBuilder(_adminConnectionString)
        {
            Database = name,
            Username = AppLogin,
            Password = AppPassword,
            Pooling = true,
            MaxPoolSize = 5,
        }.ConnectionString;
        return new TestDatabase(admin, app);
    }

    public async ValueTask DisposeAsync()
    {
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }

    internal static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
#pragma warning disable CA2100 // SQL fixo dos testes, sem entrada externa.
        command.CommandText = sql;
#pragma warning restore CA2100
        await command.ExecuteNonQueryAsync();
    }
}

public sealed record TestDatabase(string AdminConnectionString, string AppConnectionString);

[CollectionDefinition(Name)]
public sealed class PostgresTestGroup : ICollectionFixture<PostgresFixture>
{
    public const string Name = "postgres";
}
