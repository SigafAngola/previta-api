using Microsoft.Extensions.DependencyInjection;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Application.Security;
using Previta.Domain.Common;
using Previta.Domain.Platform.Tenants;

namespace Previta.UnitTests.Application;

/// <summary>Comportamento do mediador e do pipeline, independente dos casos de uso concretos.</summary>
public sealed class MediatorTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Pedido_sem_politica_de_acesso_nunca_chega_ao_handler()
    {
        var handler = new CountingHandler<UndeclaredQuery>();
        await using var app = new ApplicationHarness(s => s.AddSingleton<IRequestHandler<UndeclaredQuery, int>>(handler)).AsAdmin(Guid.CreateVersion7());

        await Assert.ThrowsAsync<InvalidOperationException>(() => app.Sender.SendAsync(new UndeclaredQuery(), Ct));
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task Pedido_anonimo_chega_ao_handler_sem_contexto()
    {
        var handler = new CountingHandler<AnonymousQuery>();
        await using var app = new ApplicationHarness(s => s.AddSingleton<IRequestHandler<AnonymousQuery, int>>(handler));

        var result = await app.Sender.SendAsync(new AnonymousQuery(), Ct);

        Assert.Equal(42, result.Value);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task Pedido_do_proprio_utilizador_exige_autenticacao()
    {
        var handler = new CountingHandler<OwnDataQuery>();
        await using var app = new ApplicationHarness(s => s.AddSingleton<IRequestHandler<OwnDataQuery, int>>(handler));

        var result = await app.Sender.SendAsync(new OwnDataQuery(), Ct);

        Assert.Equal(AccessErrors.Unauthenticated, result.Error);
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task Pedido_sem_handler_falha_com_mensagem_clara()
    {
        await using var app = new ApplicationHarness();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => app.Sender.SendAsync(new AnonymousQuery(), Ct));
        Assert.Contains(nameof(AnonymousQuery), error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Evento_de_dominio_chega_a_todos_os_consumidores()
    {
        var first = new RecordingConsumer();
        var second = new RecordingConsumer();
        await using var app = new ApplicationHarness(s => s
            .AddSingleton<IDomainEventConsumer<TenantRegistered>>(first)
            .AddSingleton<IDomainEventConsumer<TenantRegistered>>(second));
        var tenant = Tenant.Create(Guid.CreateVersion7(), "Clínica", "clinica").Value;
        var registered = Assert.IsType<TenantRegistered>(Assert.Single(tenant.DomainEvents));

        await app.Services.GetRequiredService<IDomainEventPublisher>().PublishAsync(registered, Ct);

        Assert.Equal([registered], first.Received);
        Assert.Equal([registered], second.Received);
    }

    [Fact]
    public async Task Evento_sem_consumidores_nao_falha()
    {
        await using var app = new ApplicationHarness();
        IDomainEvent registered = new TenantRegistered(Guid.CreateVersion7(), "clinica");

        await app.Services.GetRequiredService<IDomainEventPublisher>().PublishAsync(registered, Ct);
    }

    internal sealed record UndeclaredQuery : IQuery<int>;

    internal sealed record AnonymousQuery : IQuery<int>, IAllowAnonymous;

    internal sealed record OwnDataQuery : IQuery<int>, IRequireAuthenticatedUser;

    private sealed class CountingHandler<TRequest> : IRequestHandler<TRequest, int>
        where TRequest : IRequest<int>
    {
        public int Calls { get; private set; }

        public Task<UseCaseResult<int>> HandleAsync(TRequest request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(UseCaseResult<int>.Success(42));
        }
    }

    private sealed class RecordingConsumer : IDomainEventConsumer<TenantRegistered>
    {
        public List<TenantRegistered> Received { get; } = [];

        public Task HandleAsync(TenantRegistered domainEvent, CancellationToken cancellationToken)
        {
            Received.Add(domainEvent);
            return Task.CompletedTask;
        }
    }
}
