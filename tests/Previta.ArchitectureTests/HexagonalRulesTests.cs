using System.Reflection;
using NetArchTest.Rules;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Security;
using Previta.Domain.Common;

namespace Previta.ArchitectureTests;

/// <summary>
/// Regras da arquitectura hexagonal com mediador (ADR-001, ADR-021): cada caso de uso é um pedido com um único
/// handler interno, com política de acesso declarada; os adaptadores de entrada só conhecem o mediador e os
/// contratos; as portas de saída vivem em namespaces <c>Ports</c> ou <c>Abstractions</c>.
/// </summary>
public sealed class HexagonalRulesTests
{
    private static readonly Assembly Domain = typeof(Entity).Assembly;
    private static readonly Assembly Application = typeof(Previta.Application.DependencyInjection).Assembly;
    private static readonly Assembly Infrastructure = typeof(Previta.Infrastructure.DependencyInjection).Assembly;
    private static readonly Assembly Api = typeof(Program).Assembly;

    private static readonly Type[] ApplicationTypes = Application.GetTypes();

    private static IEnumerable<Type> Requests =>
        ApplicationTypes.Where(t => t is { IsClass: true, IsAbstract: false } && GenericInterfaces(t, typeof(IRequest<>)).Any());

    [Fact]
    public void Cada_pedido_tem_exactamente_um_handler()
    {
        var problems = Requests
            .Select(request => (request, handlers: ApplicationTypes.Count(t => GenericInterfaces(t, typeof(IRequestHandler<,>)).Any(i => i.GenericTypeArguments[0] == request))))
            .Where(x => x.handlers != 1)
            .Select(x => $"{x.request.Name}: {x.handlers} handlers")
            .ToList();

        Assert.True(Requests.Any(), "Nenhum pedido encontrado.");
        Assert.Empty(problems);
    }

    [Fact]
    public void Cada_pedido_declara_a_politica_de_acesso()
    {
        var authorized = ApplicationTypes
            .Where(t => t is { IsClass: true, IsAbstract: false })
            .SelectMany(t => GenericInterfaces(t, typeof(IAuthorizer<>)))
            .Select(i => i.GenericTypeArguments[0])
            .ToHashSet();

        var undeclared = Requests
            .Where(r => !typeof(IAllowAnonymous).IsAssignableFrom(r)
                && !typeof(IRequireAuthenticatedUser).IsAssignableFrom(r)
                && !authorized.Contains(r))
            .Select(r => r.Name)
            .ToList();

        Assert.Empty(undeclared);
    }

    [Fact]
    public void Pedidos_sao_records_imutaveis_e_selados()
    {
        var mutable = Requests
            .Where(r => !r.IsSealed || r.GetProperties().Any(p => p.SetMethod is { } set && !set.ReturnParameter.GetRequiredCustomModifiers().Any(m => m.Name == "IsExternalInit")))
            .Select(r => r.Name)
            .ToList();

        Assert.Empty(mutable);
    }

    [Fact]
    public void Pedidos_sao_comandos_ou_consultas()
    {
        var neither = Requests
            .Where(r => !GenericInterfaces(r, typeof(ICommand<>)).Any() && !GenericInterfaces(r, typeof(IQuery<>)).Any())
            .Select(r => r.Name)
            .ToList();

        Assert.Empty(neither);
    }

    [Theory]
    [InlineData(typeof(IRequestHandler<,>), "Handler")]
    [InlineData(typeof(IAuthorizer<>), "Authorizer")]
    [InlineData(typeof(IPipelineBehavior<,>), "Behavior")]
    public void Implementacoes_do_pipeline_sao_internas_seladas_e_bem_nomeadas(Type openGeneric, string suffix)
    {
        var wrong = ApplicationTypes
            .Where(t => t is { IsClass: true, IsAbstract: false } && GenericInterfaces(t, openGeneric).Any())
            .Where(t => t.IsPublic || !t.IsSealed || !t.Name.Split('`')[0].EndsWith(suffix, StringComparison.Ordinal))
            .Select(t => t.Name)
            .ToList();

        Assert.Empty(wrong);
    }

    [Fact]
    public void Portas_de_saida_vivem_em_Ports_ou_Abstractions()
    {
        // Interfaces de Application implementadas pelos adaptadores de Infrastructure.
        var implemented = Infrastructure.GetTypes()
            .SelectMany(t => t.GetInterfaces())
            .Where(i => i.Assembly == Application)
            .Select(i => i.IsGenericType ? i.GetGenericTypeDefinition() : i)
            .Distinct();

        var misplaced = implemented
            .Where(i => !(i.Namespace!.EndsWith(".Ports", StringComparison.Ordinal) || i.Namespace.StartsWith("Previta.Application.Abstractions", StringComparison.Ordinal)))
            .Select(i => i.FullName)
            .ToList();

        Assert.Empty(misplaced);
    }

    [Fact]
    public void Adaptadores_de_entrada_nao_usam_portas_de_saida()
    {
        // A Api só fala com o mediador e com os contratos (pedidos e DTOs); nunca com repositórios ou afins.
        var drivenPorts = ApplicationTypes
            .Where(t => t.Namespace is { } ns && ns.EndsWith(".Ports", StringComparison.Ordinal)
                && !ns.StartsWith("Previta.Application.Notifications", StringComparison.Ordinal))
            .Select(t => t.Namespace!)
            .Append("Previta.Application.Abstractions.Persistence")
            .Append("Previta.Application.Abstractions.Auditing")
            .Distinct()
            .ToArray();

        var result = Types.InAssembly(Api).ShouldNot().HaveDependencyOnAny(drivenPorts).GetResult();

        Assert.True(result.IsSuccessful, "Tipos em violação: " + string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Api_so_conhece_o_nucleo_comum_do_dominio()
    {
        // Result/Error são o vocabulário partilhado; agregados e value objects ficam atrás dos casos de uso.
        var modules = Domain.GetTypes()
            .Select(t => t.Namespace)
            .OfType<string>()
            .Where(ns => ns.StartsWith("Previta.Domain.", StringComparison.Ordinal) && ns != "Previta.Domain.Common")
            .Distinct()
            .ToArray();

        var result = Types.InAssembly(Api).ShouldNot().HaveDependencyOnAny(modules).GetResult();

        Assert.True(result.IsSuccessful, "Tipos em violação: " + string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Eventos_de_dominio_sao_records_selados()
    {
        var wrong = Domain.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IDomainEvent).IsAssignableFrom(t))
            .Where(t => !t.IsSealed || t.GetMethod("<Clone>$") is null)
            .Select(t => t.Name)
            .ToList();

        Assert.Empty(wrong);
    }

    [Fact]
    public void Value_objects_e_agregados_nao_expoem_setters_publicos()
    {
        var setters = Domain.GetTypes()
            .Where(t => typeof(Entity).IsAssignableFrom(t) || t.Namespace != "Previta.Domain.Common" && t.GetMethod("<Clone>$") is not null && !typeof(IDomainEvent).IsAssignableFrom(t))
            .SelectMany(t => t.GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(p => (t, p)))
            .Where(x => x.p.SetMethod is { IsPublic: true })
            .Select(x => $"{x.t.Name}.{x.p.Name}")
            .ToList();

        Assert.Empty(setters);
    }

    private static IEnumerable<Type> GenericInterfaces(Type type, Type openGeneric) =>
        type.GetInterfaces().Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == openGeneric);
}
