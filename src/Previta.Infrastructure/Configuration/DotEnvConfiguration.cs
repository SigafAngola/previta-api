using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Memory;
using Microsoft.Extensions.Hosting;
using Npgsql;

namespace Previta.Infrastructure.Configuration;

/// <summary>Que processo lê o .env e, por isso, com que utilizador da base se liga.</summary>
public enum DotEnvDatabaseLogin
{
    /// <summary>API: DB_APP_USER (sujeito ao RLS); com MIGRATE_ON_STARTUP=true recebe também a ligação do dono do schema.</summary>
    Application,

    /// <summary>Migrator: DB_OWNER_USER, dono do schema.</summary>
    SchemaOwner,

    /// <summary>Worker: DB_APP_USER, sem porta HTTP nem migrations.</summary>
    Worker,
}

/// <summary>
/// Em Development, lê o <c>.env</c> da raiz do repositório (o mesmo do Docker Compose) e converte-o para as chaves de configuração,
/// para que <c>dotnet run</c> use os mesmos valores que os contentores. Como corre fora do Docker, a base e o Prometheus
/// são alcançados pelas portas publicadas no host (DB_HOST_PORT, PROMETHEUS_HOST_PORT).
/// <para>
/// Variáveis de ambiente reais têm prioridade sobre o <c>.env</c>; o <c>.env</c> tem prioridade sobre appsettings e user-secrets.
/// Noutros ambientes, ou sem <c>.env</c> (por exemplo dentro de um contentor), não faz nada.
/// </para>
/// </summary>
public static class DotEnvConfiguration
{
    /// <summary>Caminho explícito para o ficheiro, em vez de o procurar junto de <see cref="RepositoryMarker"/>.</summary>
    public const string EnvFileVariable = "PREVITA_ENV_FILE";

    private const string RepositoryMarker = "Previta.slnx";

    public static ConfigurationManager AddPrevitaDotEnv(
        this ConfigurationManager configuration, IHostEnvironment environment, DotEnvDatabaseLogin login)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        if (!environment.IsDevelopment())
        {
            return configuration;
        }

        var path = FindEnvFile(environment.ContentRootPath, Directory.GetCurrentDirectory());
        if (path is null)
        {
            return configuration;
        }

        var values = Map(Parse(File.ReadAllLines(path)), login, path);

        // Variáveis de ambiente reais ganham ao .env (ex.: ConnectionStrings__Previta=... dotnet run, ou ASPNETCORE_URLS).
        var data = values
            .Where(pair => !IsSetInEnvironment(pair.Key))
            .ToDictionary(pair => pair.Key, pair => (string?)pair.Value, StringComparer.OrdinalIgnoreCase);

        configuration.Sources.Add(new MemoryConfigurationSource { InitialData = data });
        return configuration;
    }

    private static bool IsSetInEnvironment(string key)
    {
        var name = key.Replace(":", "__", StringComparison.Ordinal);
        return Environment.GetEnvironmentVariable(name) is not null
            || Environment.GetEnvironmentVariable("ASPNETCORE_" + name) is not null
            || Environment.GetEnvironmentVariable("DOTNET_" + name) is not null;
    }

    internal static string? FindEnvFile(params string[] startDirectories)
    {
        var explicitPath = Environment.GetEnvironmentVariable(EnvFileVariable);
        if (!string.IsNullOrWhiteSpace(explicitPath))
        {
            return File.Exists(explicitPath)
                ? Path.GetFullPath(explicitPath)
                : throw new InvalidOperationException($"{EnvFileVariable} aponta para '{explicitPath}', que não existe.");
        }

        foreach (var start in startDirectories)
        {
            for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
            {
                if (File.Exists(Path.Combine(dir.FullName, RepositoryMarker)))
                {
                    var candidate = Path.Combine(dir.FullName, ".env");
                    return File.Exists(candidate) ? candidate : null;
                }
            }
        }

        return null;
    }

    /// <summary>Formato do Docker Compose: KEY=VALUE, comentários com #, aspas opcionais.</summary>
    internal static Dictionary<string, string> Parse(IEnumerable<string> lines)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            var separator = line.IndexOf('=', StringComparison.Ordinal);
            if (separator <= 0)
            {
                continue;
            }

            var key = line[..separator].Trim();
            var value = line[(separator + 1)..].Trim();
            if (value.Length >= 2 && (value[0] == '"' || value[0] == '\'') && value[^1] == value[0])
            {
                value = value[1..^1];
            }
            else
            {
                // Comentário no fim da linha, só em valores sem aspas e precedido de espaço (como no Compose).
                var comment = value.IndexOf(" #", StringComparison.Ordinal);
                if (comment >= 0)
                {
                    value = value[..comment].TrimEnd();
                }
            }

            result[key] = value;
        }

        return result;
    }

    internal static Dictionary<string, string> Map(IReadOnlyDictionary<string, string> env, DotEnvDatabaseLogin login, string source)
    {
        var (userKey, passwordKey) = login == DotEnvDatabaseLogin.SchemaOwner
            ? ("DB_OWNER_USER", "DB_OWNER_PASSWORD")
            : ("DB_APP_USER", "DB_APP_PASSWORD");

        string Required(string key) =>
            env.TryGetValue(key, out var value) && value.Length > 0
                ? value
                : throw new InvalidOperationException($"Defina {key} em {source}.");

        var host = LocalHost(env);
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["ConnectionStrings:" + DependencyInjection.ConnectionStringName] = new NpgsqlConnectionStringBuilder
            {
                Host = host,
                Port = ParsePort(Required("DB_HOST_PORT"), "DB_HOST_PORT", source),
                Database = Required("DB_NAME"),
                Username = Required(userKey),
                Password = Required(passwordKey),
            }.ConnectionString,
        };

        void Optional(string configKey, string envKey)
        {
            if (env.TryGetValue(envKey, out var value) && value.Length > 0)
            {
                values[configKey] = value;
            }
        }

        Optional("Auth:Jwt:SigningKey", "JWT_SIGNING_KEY");
        Optional("Auth:PublicRegistrationEnabled", "PUBLIC_REGISTRATION_ENABLED");
        Optional("Features:SwaggerUi", "SWAGGER_UI");
        Optional("Notifications:Provider", "NOTIFICATIONS_PROVIDER");
        Optional("Notifications:Provision:ApiKey", "NOTIFICATIONS_PROVISION_API_KEY");

        // O endpoint do .env aponta para o serviço dentro da rede Docker (prometheus:9090); fora dela usa-se a porta publicada.
        if (env.TryGetValue("OTLP_METRICS_ENDPOINT", out var otlp))
        {
            values["Observability:PrometheusOtlpEndpoint"] = otlp.Length == 0
                ? string.Empty
                : new UriBuilder(otlp) { Host = host, Port = ParsePort(Required("PROMETHEUS_HOST_PORT"), "PROMETHEUS_HOST_PORT", source) }.Uri.AbsoluteUri;
        }

        // A API escuta na mesma porta que o docker-compose.prod.yml publica (API_HOST_PORT), em vez de uma porta fixa.
        if (login == DotEnvDatabaseLogin.Application && env.TryGetValue("API_HOST_PORT", out var apiPort) && apiPort.Length > 0)
        {
            values["urls"] = $"http://{host}:{ParsePort(apiPort, "API_HOST_PORT", source).ToString(CultureInfo.InvariantCulture)}";
        }

        // Migrations no arranque da API (MIGRATE_ON_STARTUP=true): a API recebe também a ligação do dono do schema.
        // Com false (por omissão) a API nunca vê essas credenciais.
        var migrateOnStartup = false;
        if (login == DotEnvDatabaseLogin.Application && env.TryGetValue("MIGRATE_ON_STARTUP", out var migrate) && migrate.Length > 0)
        {
            migrateOnStartup = bool.TryParse(migrate, out var enabled)
                ? enabled
                : throw new InvalidOperationException($"MIGRATE_ON_STARTUP em {source} tem de ser true ou false.");
            values[Persistence.DatabaseStartup.MigrateOnStartupKey] = migrateOnStartup ? "true" : "false";
            if (migrateOnStartup)
            {
                values["ConnectionStrings:" + Persistence.DatabaseStartup.MigrationsConnectionStringName] = new NpgsqlConnectionStringBuilder
                {
                    Host = host,
                    Port = ParsePort(Required("DB_HOST_PORT"), "DB_HOST_PORT", source),
                    Database = Required("DB_NAME"),
                    Username = Required("DB_OWNER_USER"),
                    Password = Required("DB_OWNER_PASSWORD"),
                }.ConnectionString;
            }
        }

        // O administrador inicial só interessa a quem aplica migrations (Migrator, ou a API com MIGRATE_ON_STARTUP=true).
        if (login == DotEnvDatabaseLogin.SchemaOwner || migrateOnStartup)
        {
            Optional("Bootstrap:AdminEmail", "BOOTSTRAP_ADMIN_EMAIL");
            Optional("Bootstrap:AdminPassword", "BOOTSTRAP_ADMIN_PASSWORD");
            Optional("Bootstrap:OrganizationName", "BOOTSTRAP_ORGANIZATION_NAME");
        }

        return values;
    }

    /// <summary>As portas são publicadas em BIND_ADDRESS; se for 0.0.0.0 (todas as interfaces), usa-se localhost.</summary>
    private static string LocalHost(IReadOnlyDictionary<string, string> env) =>
        env.TryGetValue("BIND_ADDRESS", out var bind) && bind.Length > 0 && bind != "0.0.0.0" && bind != "::"
            ? bind
            : "localhost";

    private static int ParsePort(string value, string key, string source) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var port) && port is > 0 and <= 65535
            ? port
            : throw new InvalidOperationException($"{key} em {source} tem de ser uma porta entre 1 e 65535.");
}
