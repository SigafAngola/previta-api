using System.Reflection;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Clinical.Exams;
using Previta.Application.Clinical.ExamTypes;
using Previta.Application.Clinical.Surveillance.Digest;
using Previta.Application.Identity;
using Previta.Application.Messaging;
using Previta.Application.Messaging.Behaviors;
using Previta.Application.Organization.Companies;
using Previta.Application.Organization.Workers;
using Previta.Application.Platform.Billing;
using Previta.Application.Security;
using Previta.Application.Support;
using Previta.Application.Support.Tickets;

namespace Previta.Application;

public static class DependencyInjection
{
    private static readonly Assembly ApplicationAssembly = typeof(DependencyInjection).Assembly;

    /// <summary>
    /// Regista o mediador (ADR-021), o pipeline, os casos de uso, os autorizadores, os validadores e os handlers
    /// de eventos de domínio. As portas de saída (repositórios, unidade de trabalho, auditoria) são registadas
    /// pelos adaptadores em Infrastructure.
    /// </summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<Mediator>();
        services.AddScoped<ISender>(sp => sp.GetRequiredService<Mediator>());
        services.AddScoped<IDomainEventPublisher>(sp => sp.GetRequiredService<Mediator>());

        // Ordem do pipeline: o primeiro registado é o mais exterior.
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(TelemetryBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(AuthorizationBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));

        services.AddScoped<RequestContext>();
        services.AddScoped<ITenantContext>(sp => sp.GetRequiredService<RequestContext>());
        services.AddScoped<AccessControl>();
        services.TryAddScoped<RequestSubject>();

        services.AddScoped<MemberEnrollment>();
        services.AddScoped<MemberAdministration>();
        services.AddScoped<CompanyAdministration>();
        services.AddScoped<ExamTypeAdministration>();
        services.AddScoped<ExamViews>();
        services.AddScoped<Reports.ReportBuilder>();
        services.AddScoped<ExamAdministration>();
        services.AddScoped<WorkerAdministration>();
        services.AddScoped<SessionRevocation>();
        services.AddScoped<CompanyEmployeeLimits>();
        services.AddScoped<CompanyWelcome>();
        services.AddScoped<SendSurveillanceDigests>();

        // Casos de uso ainda em serviços de aplicação (sem mediador): recuperação de password, preços e adesões
        // da plataforma e tickets de suporte. As regras de acesso estão dentro de cada handler.
        services.AddScoped<PasswordResetHandlers>();
        services.AddScoped<BillingHandlers>();
        services.AddScoped<SupportTicketAccess>();
        services.AddScoped<SupportTicketHandlers>();

        services.AddValidatorsFromAssembly(ApplicationAssembly, ServiceLifetime.Scoped, includeInternalTypes: true);
        services.AddImplementationsOf(typeof(IRequestHandler<,>));
        services.AddImplementationsOf(typeof(IAuthorizer<>));
        services.AddImplementationsOf(typeof(IDomainEventConsumer<>));

        return services;
    }

    /// <summary>Tipos concretos de Application que implementam a interface genérica aberta indicada.</summary>
    internal static IEnumerable<(Type Service, Type Implementation)> ImplementationsOf(Type openGeneric) =>
        from type in ApplicationAssembly.GetTypes()
        where type is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false }
        from service in type.GetInterfaces()
        where service.IsGenericType && service.GetGenericTypeDefinition() == openGeneric
        select (service, type);

    private static void AddImplementationsOf(this IServiceCollection services, Type openGeneric)
    {
        foreach (var (service, implementation) in ImplementationsOf(openGeneric))
        {
            services.AddScoped(service, implementation);
        }
    }
}
