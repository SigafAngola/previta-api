using Microsoft.Extensions.DependencyInjection;
using Previta.Application;
using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Abstractions.Persistence;
using Previta.Application.Common;
using Previta.Application.Identity;
using Previta.Application.Platform.Tenants.Ports;
using Previta.Application.Security;
using Previta.Domain.Identity;
using Previta.Domain.Platform.Tenants;

namespace Previta.UnitTests.Application;

/// <summary>
/// Composição real de Application (mediador, pipeline, handlers) com portas de saída falsas em memória.
/// Os testes entram pelo <see cref="ISender"/>, como os adaptadores de entrada.
/// </summary>
internal sealed class ApplicationHarness : IAsyncDisposable
{
    private readonly ServiceProvider _provider;
    private readonly AsyncServiceScope _scope;

    public ApplicationHarness(Action<IServiceCollection>? configure = null)
    {
        var services = new ServiceCollection();
        services.AddApplication();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(new AuthOptions());
        services.AddSingleton<ITenantRepository>(Tenants);
        services.AddSingleton<IUnitOfWork>(UnitOfWork);
        services.AddSingleton<IAuditWriter>(Audit);
        configure?.Invoke(services);

        _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        _scope = _provider.CreateAsyncScope();
    }

    public InMemoryTenants Tenants { get; } = new();

    public FakeUnitOfWork UnitOfWork { get; } = new();

    public RecordingAudit Audit { get; } = new();

    public ISender Sender => _scope.ServiceProvider.GetRequiredService<ISender>();

    public IServiceProvider Services => _scope.ServiceProvider;

    public ApplicationHarness AsAdmin(Guid tenantId) => As(tenantId, Roles.Tenant[Roles.TenantAdmin], []);

    public ApplicationHarness AsManager(Guid tenantId, params Guid[] companies) => As(tenantId, Roles.Tenant[Roles.CompanyAdmin], companies);

    public ApplicationHarness AsUser(Guid tenantId) => As(tenantId, Roles.Tenant[Roles.OccupationalTechnician], []);

    public async ValueTask DisposeAsync()
    {
        await _scope.DisposeAsync();
        await _provider.DisposeAsync();
    }

    private ApplicationHarness As(Guid tenantId, IReadOnlySet<string> permissions, IReadOnlyList<Guid> scope)
    {
        _scope.ServiceProvider.GetRequiredService<RequestContext>().Initialize(
            Guid.CreateVersion7(), Guid.CreateVersion7(), tenantId, Guid.CreateVersion7(), permissions, scope);
        return this;
    }

    public sealed class InMemoryTenants : ITenantRepository
    {
        public List<Tenant> Items { get; } = [];

        public Task<Tenant?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(Items.FirstOrDefault(t => t.Id == id));

        public Task<bool> CodeExistsAsync(TenantCode code, CancellationToken cancellationToken) =>
            Task.FromResult(Items.Any(t => t.Code == code));

        public Task<IReadOnlyList<Tenant>> ListByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Tenant>>(Items.Where(t => ids.Contains(t.Id)).ToList());

        public void Add(Tenant tenant) => Items.Add(tenant);
    }

    public sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int Saves { get; private set; }

        public bool FailWithUniqueViolation { get; set; }

        public Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken)
        {
            if (FailWithUniqueViolation)
            {
                return Task.FromResult(false);
            }

            Saves++;
            return Task.FromResult(true);
        }
    }

    public sealed class RecordingAudit : IAuditWriter
    {
        public List<AuditEntry> Entries { get; } = [];

        public Task WriteAsync(AuditEntry entry, CancellationToken cancellationToken)
        {
            Entries.Add(entry);
            return Task.CompletedTask;
        }
    }
}
