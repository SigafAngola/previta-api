using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Previta.Application.Identity;
using Previta.Application.Organization.Companies;
using Previta.Application.Platform.Billing;
using Previta.Application.Platform.Tenants;
using Previta.Application.Security;
using Previta.Application.Support.Tickets;

namespace Previta.Application;

public static class DependencyInjection
{
    /// <summary>
    /// Regista os casos de uso por módulo. Sem mediator: os endpoints recebem o handler por injecção (ADR-013).
    /// </summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: false);

        services.AddScoped<RequestContext>();
        services.AddScoped<ITenantContext>(sp => sp.GetRequiredService<RequestContext>());
        services.AddScoped<AccessControl>();

        services.AddPlatformModule();
        services.AddIdentityModule();
        services.AddOrganizationModule();
        services.AddSupportModule();

        return services;
    }

    private static IServiceCollection AddPlatformModule(this IServiceCollection services)
    {
        services.AddScoped<CreateTenantHandler>();
        services.AddScoped<GetTenantHandler>();
        services.AddScoped<BillingHandlers>();
        return services;
    }

    private static IServiceCollection AddIdentityModule(this IServiceCollection services)
    {
        services.AddScoped<LoginHandler>();
        services.AddScoped<RefreshHandler>();
        services.AddScoped<SessionHandlers>();
        services.AddScoped<GetMeHandler>();
        services.AddScoped<AddMemberHandler>();
        services.AddScoped<ListMembersHandler>();
        services.AddScoped<PasswordResetHandlers>();
        return services;
    }

    private static IServiceCollection AddOrganizationModule(this IServiceCollection services)
    {
        services.AddScoped<CompanyHandlers>();
        return services;
    }

    private static IServiceCollection AddSupportModule(this IServiceCollection services)
    {
        services.AddScoped<SupportTicketAccess>();
        services.AddScoped<SupportTicketHandlers>();
        return services;
    }
}
