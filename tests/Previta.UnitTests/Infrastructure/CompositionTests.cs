using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Previta.Application;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Abstractions.Persistence;
using Previta.Application.Identity.Ports;
using Previta.Application.Security;
using Previta.Infrastructure;
using Previta.Infrastructure.Identity;
using Previta.Infrastructure.Persistence;

namespace Previta.UnitTests.Infrastructure;

/// <summary>
/// Valida o DI de cada host como o arranque em Development faz (ValidateOnBuild): uma dependência em falta
/// tem de falhar aqui e não só ao correr o processo.
/// </summary>
public sealed class CompositionTests
{
    private static readonly IConfiguration Configuration = new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Previta"] = "Host=localhost;Database=previta;Username=x;Password=y",
        })
        .Build();

    [Fact]
    public async Task Migrator_resolve_o_que_precisa_sem_Application()
    {
        var services = new ServiceCollection().AddLogging();
        services.AddScoped<ITenantContext, RequestContext>();
        services.AddInfrastructure(Configuration);

        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        await using var scope = provider.CreateAsyncScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<DatabaseMigrator>());
        Assert.IsType<MissingDomainEventPublisher>(scope.ServiceProvider.GetRequiredService<IDomainEventPublisher>());
    }

    [Fact]
    public async Task Worker_valida_o_DI_sem_emissor_de_tokens()
    {
        var services = new ServiceCollection().AddLogging().AddApplication().AddInfrastructure(Configuration);

        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        Assert.IsType<UnavailableAccessTokenIssuer>(provider.GetRequiredService<IAccessTokenIssuer>());
    }

    [Fact]
    public async Task Api_usa_o_emissor_jwt_real_qualquer_que_seja_a_ordem()
    {
        var jwt = new JwtOptions { SigningKey = new string('k', 48) };
        var services = new ServiceCollection().AddLogging().AddAccessTokenIssuer(jwt).AddApplication().AddInfrastructure(Configuration);

        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        Assert.IsType<JwtAccessTokenIssuer>(provider.GetRequiredService<IAccessTokenIssuer>());
    }

    [Fact]
    public async Task Com_Application_o_publicador_e_o_mediador_qualquer_que_seja_a_ordem()
    {
        var first = new ServiceCollection().AddLogging().AddApplication().AddInfrastructure(Configuration);
        var second = new ServiceCollection().AddLogging().AddInfrastructure(Configuration).AddApplication();

        foreach (var services in new[] { first, second })
        {
            await using var provider = services.BuildServiceProvider();
            await using var scope = provider.CreateAsyncScope();
            Assert.Same(scope.ServiceProvider.GetRequiredService<ISender>(), scope.ServiceProvider.GetRequiredService<IDomainEventPublisher>());
            Assert.NotNull(scope.ServiceProvider.GetRequiredService<IUnitOfWork>());
        }
    }

    [Fact]
    public async Task Publicador_de_reserva_falha_alto_se_for_usado()
    {
        var publisher = new MissingDomainEventPublisher();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            publisher.PublishAsync(new Previta.Domain.Platform.Tenants.TenantRegistered(Guid.CreateVersion7(), "x"), TestContext.Current.CancellationToken));
    }
}
