using Previta.Api.Security;

namespace Previta.Api.Http;

/// <summary>
/// CORS para o frontend (browser noutro domínio). As origens vêm de <c>Cors:AllowedOrigins</c>, separadas por vírgula
/// (ex.: <c>https://app.previta.ao,http://localhost:5173</c>). Sem origens configuradas, nenhum browser de outro domínio
/// é aceite. A autenticação é por header Bearer, por isso não há credenciais (cookies) em CORS.
/// "*" só é aceite em Development.
/// </summary>
internal static class CorsSetup
{
    public const string SectionKey = "Cors:AllowedOrigins";

    private static readonly string[] AllowedHeaders = ["Authorization", "Content-Type", "Accept", "Accept-Language", TenantContextMiddleware.TenantHeader, CorrelationIdMiddleware.HeaderName];

    private static readonly string[] ExposedHeaders = [CorrelationIdMiddleware.HeaderName, "Retry-After", "Location"];

    public static IServiceCollection AddPrevitaCors(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        var origins = ParseOrigins(configuration[SectionKey]);
        if (origins.Contains("*") && !environment.IsDevelopment())
        {
            throw new InvalidOperationException($"{SectionKey} = \"*\" só é permitido em Development. Indique as origens do frontend.");
        }

        services.AddCors(options => options.AddDefaultPolicy(policy =>
        {
            if (origins.Contains("*"))
            {
                policy.AllowAnyOrigin();
            }
            else
            {
                policy.WithOrigins([.. origins]);
            }

            policy
                .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE")
                .WithHeaders(AllowedHeaders)
                .WithExposedHeaders(ExposedHeaders)
                .SetPreflightMaxAge(TimeSpan.FromMinutes(10));
        }));

        return services;
    }

    internal static IReadOnlyList<string> ParseOrigins(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return [];
        }

        var origins = new List<string>();
        foreach (var raw in value.Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (raw == "*")
            {
                origins.Add(raw);
                continue;
            }

            if (!Uri.TryCreate(raw, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") || uri.AbsolutePath != "/" || !string.IsNullOrEmpty(uri.Query))
            {
                throw new InvalidOperationException($"Origem CORS inválida em {SectionKey}: \"{raw}\". Use esquema e host, sem caminho (ex.: https://app.previta.ao).");
            }

            origins.Add(uri.GetLeftPart(UriPartial.Authority));
        }

        return origins;
    }
}
