using Previta.Application;
using Previta.Infrastructure;
using Previta.Worker;
using Serilog;
using Serilog.Formatting.Compact;

// Content root = pasta do executável, para encontrar os appsettings também com "dotnet run" a partir da raiz.
var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { Args = args, ContentRootPath = AppContext.BaseDirectory });

builder.Services.AddSerilog((services, logger) => logger
    .ReadFrom.Configuration(builder.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .Enrich.WithProperty("Application", "previta-worker")
    .WriteTo.Console(new RenderedCompactJsonFormatter()));

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// Os jobs (outbox, alertas, exportações) são registados nas fases seguintes.
builder.Services.AddHostedService<WorkerLifecycle>();

await builder.Build().RunAsync();
