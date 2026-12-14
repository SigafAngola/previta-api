using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Previta.Application.Messaging;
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
        // preserveStaticLogger: cada host tem o seu logger (não partilha o Log.Logger estático do processo).
        builder.Logging.ClearProviders();
        builder.Services.AddSerilog(
            (services, logger) => logger
            .ReadFrom.Configuration(builder.Configuration)
            .ReadFrom.Services(services)
            .Enrich.FromLogContext()
            .Enrich.WithProperty("Application", "previta-api")
            .WriteTo.Console(new RenderedCompactJsonFormatter()),
            preserveStaticLogger: true,
            writeToProviders: true);

        var otlpEndpoint = builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"];

        // Métricas para o Prometheus pelo receptor OTLP dele (ex.: http://prometheus:9090/api/v1/otlp/v1/metrics).
        var prometheusOtlp = builder.Configuration["Observability:PrometheusOtlpEndpoint"];

        builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService("previta-api"))
            .WithTracing(tracing =>
            {
                tracing
                    .AddAspNetCoreInstrumentation(options => options.Filter = ctx => !ctx.Request.Path.StartsWithSegments("/health", StringComparison.Ordinal))
                    .AddHttpClientInstrumentation()
                    .AddSource("Npgsql")
                    .AddSource(ApplicationTelemetry.Name);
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
                    .AddMeter(ApplicationTelemetry.Name)
                    .AddRuntimeInstrumentationIfAvailable();
                if (!string.IsNullOrWhiteSpace(prometheusOtlp))
                {
                    metrics.AddOtlpExporter((exporter, reader) =>
                    {
                        exporter.Endpoint = new Uri(prometheusOtlp);
                        exporter.Protocol = OpenTelemetry.Exporter.OtlpExportProtocol.HttpProtobuf;
                        reader.PeriodicExportingMetricReaderOptions.ExportIntervalMilliseconds = 15_000;
                    });
                }
                else if (!string.IsNullOrWhiteSpace(otlpEndpoint))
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
            // Logger do próprio host (não o estático), para que cada instância escreva nos seus destinos.
            options.Logger = app.ApplicationServices.GetService<Serilog.ILogger>();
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
