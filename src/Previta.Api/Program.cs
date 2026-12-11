using System.Text.Json.Serialization;
using Previta.Api.Endpoints.Platform;
using Previta.Api.Health;
using Previta.Api.Http;
using Previta.Api.Observability;
using Previta.Application;
using Previta.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

builder.AddPrevitaObservability();

builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddPrevitaProblemDetails();
builder.Services.AddOpenApi("v1");

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddHealthChecks()
    .AddInfrastructureHealthChecks(HealthEndpoints.ReadyTag);

var app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UsePrevitaRequestLogging();
app.UseExceptionHandler();
app.UseStatusCodePages();

app.MapOpenApi("/openapi/{documentName}.json");
app.MapPrevitaHealthEndpoints();

var api = app.MapGroup("/api/v1");

// Endpoints de arranque da plataforma: só activos por configuração até existir autenticação (Fase 3).
if (app.Configuration.GetValue<bool>("Features:PlatformBootstrapEndpoints"))
{
    api.MapTenantEndpoints();
}

await app.RunAsync();

/// <summary>Ponto de entrada; público para os testes com WebApplicationFactory.</summary>
public partial class Program;
