using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Previta.Application.Security;
using Previta.Infrastructure;
using Previta.Infrastructure.Configuration;
using Previta.Infrastructure.Identity;
using Previta.Infrastructure.Persistence;
using Previta.Infrastructure.Seeding;
using Serilog;
using Serilog.Formatting.Compact;

// Job one-shot: aplica as migrations, corre o seeder de produção (administrador de plataforma e dados base) e termina (ADR-015). Código de saída diferente de 0 bloqueia o deploy.
// Content root = pasta do executável, para encontrar os appsettings também com "dotnet run" a partir da raiz.
var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { Args = args, ContentRootPath = AppContext.BaseDirectory });

// Em Development, "dotnet run" usa os valores do .env da raiz (os mesmos do Docker Compose), com o dono do schema.
builder.Configuration.AddPrevitaDotEnv(builder.Environment, DotEnvDatabaseLogin.SchemaOwner);

builder.Services.AddSerilog((services, logger) => logger
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.WithProperty("Application", "previta-migrator")
    .WriteTo.Console(new RenderedCompactJsonFormatter()));

// O migrator não tem utilizador nem tenant: o contexto fica vazio (filtros de tenant devolvem nada).
builder.Services.AddScoped<ITenantContext, RequestContext>();
builder.Services.AddInfrastructure(builder.Configuration);

using var host = builder.Build();
using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(10));

try
{
    await using var scope = host.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<DatabaseMigrator>().MigrateAsync(cts.Token);

    // Seeder de produção: só dados base. O administrador de plataforma e o catálogo clínico base das organizações
    // que ainda não o têm. Organizações, empresas, trabalhadores e preços são criados na aplicação.
    await scope.ServiceProvider.GetRequiredService<BootstrapSeeder>().SeedAsync(
        builder.Configuration["Bootstrap:AdminEmail"],
        builder.Configuration["Bootstrap:AdminPassword"],
        cts.Token);
    await host.Services.GetRequiredService<TenantDefaults>().EnsureAllAsync(cts.Token);

    // Dados de demonstração para o frontend: só fora de Production e só quando pedido (Seed:DemoData=true).
    if (builder.Configuration.GetValue<bool>("Seed:DemoData"))
    {
        if (builder.Environment.IsProduction())
        {
            throw new InvalidOperationException("Seed:DemoData não pode ser usado em Production.");
        }

        await host.Services.GetRequiredService<DemoDataSeeder>().SeedAsync(builder.Configuration["Seed:DemoPassword"], cts.Token);
    }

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
