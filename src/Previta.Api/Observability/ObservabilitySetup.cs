using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;
using Serilog.Formatting.Compact;

namespace Previta.Api.Observability;

internal static class ObservabilitySetup
{
    /// <summary>
    /// Logs JSON estruturados (Serilog) e traces/métricas OpenTelemetry.
    /// O exportador OTLP só é activado quando OTEL_EXPORTER_OTLP_ENDPOINT está definido.
    /// </summary>
    public static WebApplicationBuilder AddPrevitaObservability(this WebApplicationBuilder builder)
    {
        // Serilog substitui os providers por omissão; writeToProviders mantém providers registados explicitamente.
        builder.Logging.ClearProviders();
        builder.Services.AddSerilog(
            (services, logger) => logger
            .ReadFrom.Configuration(builder.Configuration)
            .ReadFrom.Services(services)
            .Enrich.FromLogContext()
            .Enrich.WithProperty("Application", "previta-api")
            .WriteTo.Console(new RenderedCompactJsonFormatter()),
            writeToProviders: true);

        var otlpEndpoint = builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"];

        builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService("previta-api"))
            .WithTracing(tracing =>
            {
                tracing
                    .AddAspNetCoreInstrumentation(options => options.Filter = ctx => !ctx.Request.Path.StartsWithSegments("/health", StringComparison.Ordinal))
                    .AddHttpClientInstrumentation()
                    .AddSource("Npgsql");
                if (!string.IsNullOrWhiteSpace(otlpEndpoint))
                {
                    tracing.AddOtlpExporter();
                }
            })
            .WithMetrics(metrics =>
            {
                metrics
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddRuntimeInstrumentationIfAvailable();
                if (!string.IsNullOrWhiteSpace(otlpEndpoint))
                {
                    metrics.AddOtlpExporter();
                }
            });

        return builder;
    }

    /// <summary>
    /// Uma linha de log por pedido, só com método, rota, estado e duração.
    /// Não regista query string, headers nem corpo, que podem conter dados pessoais.
    /// </summary>
    public static IApplicationBuilder UsePrevitaRequestLogging(this IApplicationBuilder app) =>
        app.UseSerilogRequestLogging(options =>
        {
            // Logger do contentor de DI, não o Log.Logger estático: com vários hosts no mesmo processo
            // (testes em paralelo) o estático fica com o último host criado e os logs iam para o sítio errado.
            options.Logger = app.ApplicationServices.GetRequiredService<Serilog.ILogger>();
            options.MessageTemplate = "HTTP {RequestMethod} {RequestPath} respondeu {StatusCode} em {Elapsed:0.0} ms";
            options.GetLevel = (ctx, _, ex) => ex is not null || ctx.Response.StatusCode >= 500
                ? Serilog.Events.LogEventLevel.Error
                : ctx.Request.Path.StartsWithSegments("/health", StringComparison.Ordinal)
                    ? Serilog.Events.LogEventLevel.Verbose
                    : Serilog.Events.LogEventLevel.Information;
        });

    private static MeterProviderBuilder AddRuntimeInstrumentationIfAvailable(this MeterProviderBuilder metrics) =>
        metrics.AddMeter("System.Runtime");
}
