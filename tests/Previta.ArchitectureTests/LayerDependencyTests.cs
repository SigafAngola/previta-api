using System.Reflection;
using NetArchTest.Rules;
using Previta.Domain.Common;

namespace Previta.ArchitectureTests;

/// <summary>
/// Impede dependências no sentido errado: Api → Application → Domain; Infrastructure → Application e Domain.
/// </summary>
public sealed class LayerDependencyTests
{
    private static readonly Assembly Domain = typeof(Entity).Assembly;
    private static readonly Assembly Application = typeof(Previta.Application.DependencyInjection).Assembly;
    private static readonly Assembly Infrastructure = typeof(Previta.Infrastructure.DependencyInjection).Assembly;
    private static readonly Assembly Api = typeof(Program).Assembly;

    [Theory]
    [InlineData("Previta.Application")]
    [InlineData("Previta.Infrastructure")]
    [InlineData("Previta.Api")]
    [InlineData("Previta.Worker")]
    [InlineData("Microsoft.EntityFrameworkCore")]
    [InlineData("Npgsql")]
    [InlineData("Microsoft.AspNetCore")]
    [InlineData("Microsoft.Extensions")]
    [InlineData("FluentValidation")]
    [InlineData("Serilog")]
    public void Domain_nao_depende_de(string forbidden)
    {
        AssertNoDependency(Types.InAssembly(Domain), forbidden);
    }

    [Theory]
    [InlineData("Previta.Infrastructure")]
    [InlineData("Previta.Api")]
    [InlineData("Previta.Worker")]
    [InlineData("Microsoft.EntityFrameworkCore")]
    [InlineData("Npgsql")]
    [InlineData("Microsoft.AspNetCore")]
    [InlineData("Serilog")]
    public void Application_nao_depende_de(string forbidden)
    {
        AssertNoDependency(Types.InAssembly(Application), forbidden);
    }

    [Theory]
    [InlineData("Previta.Api")]
    [InlineData("Previta.Worker")]
    [InlineData("Microsoft.AspNetCore")]
    public void Infrastructure_nao_depende_de(string forbidden)
    {
        AssertNoDependency(Types.InAssembly(Infrastructure), forbidden);
    }

    [Fact]
    public void Endpoints_nao_usam_tipos_do_dominio_directamente()
    {
        // Os endpoints só traduzem HTTP para casos de uso: regras de domínio ficam em Domain/Application.
        var types = Types.InAssembly(Api).That().ResideInNamespace("Previta.Api.Endpoints");
        AssertNoDependency(types, "Previta.Domain");
    }

    [Fact]
    public void Endpoints_nao_acedem_a_persistencia()
    {
        var types = Types.InAssembly(Api).That().ResideInNamespace("Previta.Api.Endpoints");
        AssertNoDependency(types, "Previta.Infrastructure");
        AssertNoDependency(Types.InAssembly(Api).That().ResideInNamespace("Previta.Api.Endpoints"), "Microsoft.EntityFrameworkCore");
    }

    [Fact]
    public void Adaptadores_de_infraestrutura_nao_sao_publicos()
    {
        var result = Types.InAssembly(Infrastructure)
            .That().ResideInNamespace("Previta.Infrastructure.Persistence.Repositories")
            .Should().NotBePublic()
            .GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    [Fact]
    public void Agregados_sao_selados()
    {
        var result = Types.InAssembly(Domain)
            .That().Inherit(typeof(AggregateRoot))
            .Should().BeSealed()
            .GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    private static void AssertNoDependency(PredicateList types, string forbidden)
    {
        var result = types.ShouldNot().HaveDependencyOn(forbidden).GetResult();
        Assert.True(result.IsSuccessful, Describe(result));
    }

    private static void AssertNoDependency(Types types, string forbidden)
    {
        var result = types.ShouldNot().HaveDependencyOn(forbidden).GetResult();
        Assert.True(result.IsSuccessful, Describe(result));
    }

    private static string Describe(NetArchTest.Rules.TestResult result) =>
        result.IsSuccessful
            ? string.Empty
            : "Tipos em violação: " + string.Join(", ", result.FailingTypeNames ?? []);
}
