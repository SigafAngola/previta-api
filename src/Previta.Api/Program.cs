using System.Text.Json.Serialization;
using Previta.Api.Endpoints.Identity;
using Previta.Api.Endpoints.Organization;
using Previta.Api.Endpoints.Platform;
using Previta.Api.Endpoints.Support;
using Previta.Api.Health;
using Previta.Api.Http;
using Previta.Api.Observability;
using Previta.Api.OpenApi;
using Previta.Api.Security;
using Previta.Application;
using Previta.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

builder.AddPrevitaObservability();

builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddPrevitaProblemDetails();
builder.Services.AddPrevitaOpenApi();

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddEmailDispatcher();
builder.Services.AddPrevitaAuthentication(builder.Configuration);
builder.Services.AddPrevitaRateLimiting(builder.Configuration);
builder.Services.AddPrevitaCors(builder.Configuration, builder.Environment);

builder.Services.AddHealthChecks()
    .AddInfrastructureHealthChecks(HealthEndpoints.ReadyTag);

var app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UsePrevitaRequestLogging();
app.UseExceptionHandler();
app.UseStatusCodePages();

// CORS antes da autenticação: o preflight (OPTIONS) não leva token.
app.UseCors();

app.UseAuthentication();
app.UseMiddleware<TenantContextMiddleware>();
app.UseRateLimiter();
app.UseAuthorization();

app.MapOpenApi("/openapi/{documentName}.json");
app.UsePrevitaSwaggerUi();
app.MapPrevitaHealthEndpoints();

var api = app.MapGroup("/api/v1");
api.MapAuthEndpoints();
api.MapMemberEndpoints();
api.MapCompanyEndpoints();
api.MapSupportTicketEndpoints();
api.MapTenantEndpoints();
api.MapBillingEndpoints();

await app.RunAsync();

/// <summary>Ponto de entrada; público para os testes com WebApplicationFactory.</summary>
public partial class Program;
