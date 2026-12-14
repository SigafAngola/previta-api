using Npgsql;
using Previta.Infrastructure.Configuration;

namespace Previta.UnitTests.Infrastructure;

/// <summary>Leitura do .env para "dotnet run" em Development.</summary>
public sealed class DotEnvConfigurationTests
{
    private static readonly Dictionary<string, string> Env = DotEnvConfiguration.Parse(
    [
        "# comentário",
        "",
        "BIND_ADDRESS=127.0.0.1",
        "DB_HOST=postgres",
        "DB_PORT=5432",
        "DB_HOST_PORT=15432",
        "DB_NAME=previta",
        "DB_OWNER_USER=previta",
        "DB_OWNER_PASSWORD=dono@@;pass",
        "DB_APP_USER=previta_api",
        "DB_APP_PASSWORD=previta@@@321",
        "PROMETHEUS_HOST_PORT=19090",
        "API_HOST_PORT=18080",
        "OTLP_METRICS_ENDPOINT=http://prometheus:9090/api/v1/otlp/v1/metrics",
        "JWT_SIGNING_KEY=\"chave com espaços\"",
        "SWAGGER_UI=true # comentário no fim",
        "NOTIFICATIONS_PROVIDER=None",
        "NOTIFICATIONS_PROVISION_API_KEY=",
        "SMTP_FROM_NAME=PREVITA Alertas",
        "BOOTSTRAP_ADMIN_EMAIL=admin@previta.local",
        "BOOTSTRAP_ADMIN_PASSWORD=Altere-1",
    ]);

    [Fact]
    public void Parse_ignora_comentarios_e_tira_aspas()
    {
        Assert.Equal("chave com espaços", Env["JWT_SIGNING_KEY"]);
        Assert.Equal("true", Env["SWAGGER_UI"]);
        Assert.Equal("PREVITA Alertas", Env["SMTP_FROM_NAME"]);
        Assert.Equal(string.Empty, Env["NOTIFICATIONS_PROVISION_API_KEY"]);
        Assert.DoesNotContain(Env.Keys, key => key.StartsWith('#'));
    }

    [Fact]
    public void Api_liga_se_com_o_utilizador_da_aplicacao_pela_porta_do_host()
    {
        var values = DotEnvConfiguration.Map(Env, DotEnvDatabaseLogin.Application, ".env");
        var cs = new NpgsqlConnectionStringBuilder(values["ConnectionStrings:Previta"]);

        Assert.Equal("127.0.0.1", cs.Host);
        Assert.Equal(15432, cs.Port);
        Assert.Equal("previta", cs.Database);
        Assert.Equal("previta_api", cs.Username);
        Assert.Equal("previta@@@321", cs.Password);
        Assert.Equal("chave com espaços", values["Auth:Jwt:SigningKey"]);
        Assert.Equal("http://127.0.0.1:19090/api/v1/otlp/v1/metrics", values["Observability:PrometheusOtlpEndpoint"]);
        Assert.Equal("http://127.0.0.1:18080", values["urls"]);
        Assert.False(values.ContainsKey("Notifications:Provision:ApiKey"));
        Assert.False(values.ContainsKey("Bootstrap:AdminPassword"));
    }

    [Fact]
    public void Migrator_liga_se_com_o_dono_do_schema_e_recebe_o_admin_inicial()
    {
        var values = DotEnvConfiguration.Map(Env, DotEnvDatabaseLogin.SchemaOwner, ".env");
        var cs = new NpgsqlConnectionStringBuilder(values["ConnectionStrings:Previta"]);

        Assert.Equal("previta", cs.Username);
        Assert.Equal("dono@@;pass", cs.Password);
        Assert.Equal("admin@previta.local", values["Bootstrap:AdminEmail"]);
        Assert.False(values.ContainsKey("urls"));
        Assert.Equal("Altere-1", values["Bootstrap:AdminPassword"]);
    }

    [Fact]
    public void Bind_em_todas_as_interfaces_usa_localhost()
    {
        var env = new Dictionary<string, string>(Env) { ["BIND_ADDRESS"] = "0.0.0.0" };
        var values = DotEnvConfiguration.Map(env, DotEnvDatabaseLogin.Application, ".env");

        Assert.Equal("localhost", new NpgsqlConnectionStringBuilder(values["ConnectionStrings:Previta"]).Host);
    }

    [Fact]
    public void Variavel_da_base_em_falta_da_erro_com_o_nome()
    {
        var env = new Dictionary<string, string>(Env) { ["DB_APP_PASSWORD"] = string.Empty };

        var error = Assert.Throws<InvalidOperationException>(() => DotEnvConfiguration.Map(env, DotEnvDatabaseLogin.Application, ".env"));
        Assert.Contains("DB_APP_PASSWORD", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Otlp_vazio_desliga_as_metricas()
    {
        var env = new Dictionary<string, string>(Env) { ["OTLP_METRICS_ENDPOINT"] = string.Empty };

        Assert.Equal(string.Empty, DotEnvConfiguration.Map(env, DotEnvDatabaseLogin.Application, ".env")["Observability:PrometheusOtlpEndpoint"]);
    }

    [Fact]
    public void Sem_migrations_no_arranque_a_api_nunca_ve_o_dono_do_schema()
    {
        var env = new Dictionary<string, string>(Env) { ["MIGRATE_ON_STARTUP"] = "false" };

        var values = DotEnvConfiguration.Map(env, DotEnvDatabaseLogin.Application, ".env");

        Assert.Equal("false", values["Database:MigrateOnStartup"]);
        Assert.False(values.ContainsKey("ConnectionStrings:PrevitaMigrations"));
        Assert.False(values.ContainsKey("Bootstrap:AdminPassword"));
    }

    [Fact]
    public void Com_migrations_no_arranque_a_api_recebe_o_dono_do_schema_e_o_admin_inicial()
    {
        var env = new Dictionary<string, string>(Env) { ["MIGRATE_ON_STARTUP"] = "true" };

        var values = DotEnvConfiguration.Map(env, DotEnvDatabaseLogin.Application, ".env");

        Assert.Equal("true", values["Database:MigrateOnStartup"]);
        Assert.Equal("previta_api", new NpgsqlConnectionStringBuilder(values["ConnectionStrings:Previta"]).Username);
        var owner = new NpgsqlConnectionStringBuilder(values["ConnectionStrings:PrevitaMigrations"]);
        Assert.Equal(("previta", "dono@@;pass"), (owner.Username, owner.Password));
        Assert.Equal("Altere-1", values["Bootstrap:AdminPassword"]);
    }

    [Fact]
    public void Migrate_on_startup_invalido_da_erro_claro()
    {
        var env = new Dictionary<string, string>(Env) { ["MIGRATE_ON_STARTUP"] = "sim" };

        var error = Assert.Throws<InvalidOperationException>(() => DotEnvConfiguration.Map(env, DotEnvDatabaseLogin.Application, ".env"));
        Assert.Contains("MIGRATE_ON_STARTUP", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Worker_nao_recebe_porta_nem_migrations()
    {
        var env = new Dictionary<string, string>(Env) { ["MIGRATE_ON_STARTUP"] = "true" };

        var values = DotEnvConfiguration.Map(env, DotEnvDatabaseLogin.Worker, ".env");

        Assert.Equal("previta_api", new NpgsqlConnectionStringBuilder(values["ConnectionStrings:Previta"]).Username);
        Assert.False(values.ContainsKey("urls"));
        Assert.False(values.ContainsKey("Database:MigrateOnStartup"));
        Assert.False(values.ContainsKey("ConnectionStrings:PrevitaMigrations"));
    }
}
