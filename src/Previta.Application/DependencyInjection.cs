using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Previta.Application.Platform.Tenants;

namespace Previta.Application;

public static class DependencyInjection
{
    /// <summary>
    /// Regista os casos de uso por módulo. Sem mediator: os endpoints recebem o handler por injecção (ADR-013).
    /// </summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: false);

        services.AddPlatformModule();

        return services;
    }

    private static IServiceCollection AddPlatformModule(this IServiceCollection services)
    {
        services.AddScoped<CreateTenantHandler>();
        services.AddScoped<GetTenantHandler>();
        return services;
    }
}
