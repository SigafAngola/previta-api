using Previta.Application;
using Previta.Infrastructure;
using Previta.Infrastructure.Configuration;
using Previta.Worker;
using Serilog;
using Serilog.Formatting.Compact;

// Content root = pasta do executável, para encontrar os appsettings também com "dotnet run" a partir da raiz.
var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { Args = args, ContentRootPath = AppContext.BaseDirectory });

// Em Development, "dotnet run" usa os valores do .env da raiz (os mesmos do Docker Compose).
builder.Configuration.AddPrevitaDotEnv(builder.Environment, DotEnvDatabaseLogin.Worker);

builder.Services.AddSerilog((services, logger) => logger
    .ReadFrom.Configuration(builder.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .Enrich.WithProperty("Application", "previta-worker")
    .WriteTo.Console(new RenderedCompactJsonFormatter()));

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// Verifica e desactiva entidades cuja licença expirou.
builder.Services.AddHostedService<WorkerLifecycle>();
builder.Services.AddHostedService<LicenseExpiryWorker>();

// Resumo semanal de exames vencidos e a vencer para o RH (segunda-feira, 07:00 de Luanda) e envio dos emails.
builder.Services.AddEmailDispatcher();
builder.Services.AddHostedService<SurveillanceDigestWorker>();

await builder.Build().RunAsync();
