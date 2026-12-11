using Previta.Application;
using Previta.Infrastructure;
using Previta.Worker;
using Serilog;
using Serilog.Formatting.Compact;

var builder = Host.CreateApplicationBuilder(args);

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
