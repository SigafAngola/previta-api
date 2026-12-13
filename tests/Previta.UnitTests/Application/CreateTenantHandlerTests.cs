using Previta.Application.Auditing;
using Previta.Application.Common;
using Previta.Application.Platform.Tenants;
using Previta.Application.Security;
using Previta.Domain.Identity;
using Previta.Domain.Platform.Tenants;

namespace Previta.UnitTests.Application;

public sealed class CreateTenantHandlerTests
{
    private readonly InMemoryTenants _tenants = new();
    private readonly FakeUnitOfWork _unitOfWork = new();

    private readonly RequestContext _context = PlatformAdmin();

    private CreateTenantHandler CreateHandler() =>
        new(new CreateTenantValidator(), _context, new AccessControl(_context), _tenants, new NullAudit(), _unitOfWork);

    [Fact]
    public async Task Utilizador_sem_papel_de_plataforma_e_recusado()
    {
        var tenantAdmin = new RequestContext();
        tenantAdmin.Initialize(Guid.CreateVersion7(), Guid.CreateVersion7(), null, Guid.CreateVersion7(), Guid.CreateVersion7(), Roles.Tenant[Roles.TenantAdmin], []);
        var handler = new CreateTenantHandler(new CreateTenantValidator(), tenantAdmin, new AccessControl(tenantAdmin), _tenants, new NullAudit(), _unitOfWork);

        var result = await handler.HandleAsync(new CreateTenantCommand("X", "xyz"), TestContext.Current.CancellationToken);

        Assert.Equal(AccessErrors.Forbidden, result.Error);
        Assert.Equal(0, _unitOfWork.Saves);
    }

    private static RequestContext PlatformAdmin()
    {
        var context = new RequestContext();
        context.Initialize(Guid.CreateVersion7(), Guid.CreateVersion7(), Roles.PlatformSuperAdmin, null, null, Roles.Platform[Roles.PlatformSuperAdmin], []);
        return context;
    }

    private sealed class NullAudit : IAuditWriter
    {
        public Task WriteAsync(AuditEntry entry, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    [Fact]
    public async Task Cria_tenant_e_grava()
    {
        var result = await CreateHandler().HandleAsync(new CreateTenantCommand("Clínica Luanda", "clinica-luanda"), TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal("clinica-luanda", result.Value.Code);
        Assert.Equal("Active", result.Value.Status);
        Assert.Equal(1, _unitOfWork.Saves);
        Assert.Single(_tenants.Items);
    }

    [Fact]
    public async Task Pedido_invalido_devolve_erros_por_campo_sem_gravar()
    {
        var result = await CreateHandler().HandleAsync(new CreateTenantCommand("", null), TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal(ValidationExtensions.ValidationErrorCode, result.Error!.Code);
        Assert.Contains("Name", result.FieldErrors!.Keys);
        Assert.Contains("Code", result.FieldErrors!.Keys);
        Assert.Equal(0, _unitOfWork.Saves);
    }

    [Fact]
    public async Task Codigo_repetido_devolve_conflito()
    {
        _tenants.Add(Tenant.Create(Guid.CreateVersion7(), "Outra", "clinica-luanda").Value);

        var result = await CreateHandler().HandleAsync(new CreateTenantCommand("Clínica Luanda", "Clinica-Luanda"), TestContext.Current.CancellationToken);

        Assert.Equal(TenantErrors.CodeTaken, result.Error);
        Assert.Equal(0, _unitOfWork.Saves);
    }

    [Fact]
    public async Task Violacao_de_unicidade_na_gravacao_devolve_conflito()
    {
        _unitOfWork.FailWithUniqueViolation = true;

        var result = await CreateHandler().HandleAsync(new CreateTenantCommand("Clínica", "clinica"), TestContext.Current.CancellationToken);

        Assert.Equal(TenantErrors.CodeTaken, result.Error);
    }

    private sealed class InMemoryTenants : ITenantRepository
    {
        public List<Tenant> Items { get; } = [];

        public Task<Tenant?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(Items.FirstOrDefault(t => t.Id == id));

        public Task<bool> CodeExistsAsync(TenantCode code, CancellationToken cancellationToken) =>
            Task.FromResult(Items.Any(t => t.Code == code));

        public void Add(Tenant tenant) => Items.Add(tenant);
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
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
}
