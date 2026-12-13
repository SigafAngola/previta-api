using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Previta.Api.OpenApi;

internal static class OpenApiSetup
{
    public const string BearerScheme = "Bearer";

    /// <summary>
    /// Documento OpenAPI 3.1 com o esquema Bearer (JWT) declarado e aplicado às operações que exigem autenticação.
    /// </summary>
    public static IServiceCollection AddPrevitaOpenApi(this IServiceCollection services)
    {
        services.AddOpenApi("v1", options =>
        {
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info = new OpenApiInfo
                {
                    Title = "PREVITA API",
                    Version = "v1",
                    Description = "API REST de gestão de saúde ocupacional. Autentique-se em POST /api/v1/auth/login e use o accessToken como Bearer. "
                        + "Com várias memberships, indique o tenant activo no header X-Tenant-Id.",
                };
                document.Components ??= new OpenApiComponents();
                document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
                document.Components.SecuritySchemes[BearerScheme] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT",
                    Description = "Access token devolvido por /api/v1/auth/login (válido 10 minutos).",
                };
                return Task.CompletedTask;
            });

            options.AddOperationTransformer((operation, context, _) =>
            {
                var requiresAuth = context.Description.ActionDescriptor.EndpointMetadata
                    .OfType<Microsoft.AspNetCore.Authorization.IAuthorizeData>().Any();
                if (requiresAuth)
                {
                    operation.Security ??= [];
                    operation.Security.Add(new OpenApiSecurityRequirement
                    {
                        [new OpenApiSecuritySchemeReference(BearerScheme, context.Document)] = [],
                    });
                }

                return Task.CompletedTask;
            });
        });

        return services;
    }

    /// <summary>Swagger UI em /swagger, sobre o documento /openapi/v1.json. Activo por configuração.</summary>
    public static WebApplication UsePrevitaSwaggerUi(this WebApplication app)
    {
        if (app.Configuration.GetValue<bool>("Features:SwaggerUi"))
        {
            app.UseSwaggerUI(options =>
            {
                options.SwaggerEndpoint("/openapi/v1.json", "PREVITA API v1");
                options.RoutePrefix = "swagger";
                options.DocumentTitle = "PREVITA API";
                options.EnablePersistAuthorization();
            });
        }

        return app;
    }
}
