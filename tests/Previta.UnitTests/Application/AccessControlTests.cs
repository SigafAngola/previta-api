using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.UnitTests.Application;

/// <summary>Tabela de decisão de autorização (RBAC + ABAC) com os papéis ADMIN, MANAGER e USER.</summary>
public sealed class AccessControlTests
{
    private static readonly Guid TenantA = Guid.CreateVersion7();
    private static readonly Guid TenantB = Guid.CreateVersion7();
    private static readonly Guid Company1 = Guid.CreateVersion7();
    private static readonly Guid Company2 = Guid.CreateVersion7();

    private static AccessControl For(Guid? tenant, string[] roles, Guid[]? scope = null)
    {
        var context = new RequestContext();
        var permissions = new HashSet<string>(Roles.PermissionsFor(roles, Roles.Tenant), StringComparer.Ordinal);
        context.Initialize(Guid.CreateVersion7(), Guid.CreateVersion7(), tenant, tenant is null ? null : Guid.CreateVersion7(), permissions, scope ?? []);
        return new AccessControl(context);
    }

    [Fact]
    public void Nao_autenticado_e_negado()
    {
        var decision = new AccessControl(new RequestContext()).CanInTenant(Permissions.CompaniesRead);
        Assert.False(decision.Allowed);
        Assert.Equal("não autenticado", decision.Reason);
    }

    [Fact]
    public void Sem_tenant_activo_e_negado()
    {
        var decision = For(null, []).CanInTenant(Permissions.CompaniesRead);
        Assert.False(decision.Allowed);
        Assert.Equal("sem tenant activo", decision.Reason);
    }

    [Theory]
    [InlineData(Roles.TenantAdmin, Permissions.OrganizationManage, true)]
    [InlineData(Roles.TenantAdmin, Permissions.CompanyLimitsManage, true)]
    [InlineData(Roles.TenantAdmin, Permissions.WorkersManage, true)]
    [InlineData(Roles.CompanyAdmin, Permissions.MembersManage, true)]
    [InlineData(Roles.CompanyAdmin, Permissions.WorkersManage, true)]
    [InlineData(Roles.CompanyAdmin, Permissions.CompanyLimitsManage, false)]
    [InlineData(Roles.CompanyAdmin, Permissions.OrganizationManage, false)]
    [InlineData(Roles.OccupationalTechnician, Permissions.CompaniesRead, true)]
    [InlineData(Roles.OccupationalTechnician, Permissions.WorkersRead, true)]
    [InlineData(Roles.OccupationalTechnician, Permissions.WorkersManage, false)]
    [InlineData(Roles.OccupationalTechnician, Permissions.MembersRead, false)]
    public void Papel_concede_apenas_as_suas_permissoes(string role, string permission, bool expected)
    {
        Assert.Equal(expected, For(TenantA, [role]).CanInTenant(permission).Allowed);
    }

    [Fact]
    public void Recurso_de_outro_tenant_e_negado()
    {
        var decision = For(TenantA, [Roles.TenantAdmin]).CanAccessCompany(Permissions.CompaniesRead, TenantB, Company1);
        Assert.False(decision.Allowed);
        Assert.Equal("recurso de outro tenant", decision.Reason);
    }

    [Fact]
    public void Ambito_de_empresas_e_respeitado()
    {
        var access = For(TenantA, [Roles.CompanyAdmin], [Company1]);
        Assert.True(access.CanAccessCompany(Permissions.WorkersManage, TenantA, Company1).Allowed);
        Assert.False(access.CanAccessCompany(Permissions.WorkersManage, TenantA, Company2).Allowed);
    }

    [Fact]
    public void Gestor_so_alcanca_ambitos_contidos_no_seu_e_nunca_todas_as_empresas()
    {
        var manager = For(TenantA, [Roles.CompanyAdmin], [Company1, Company2]);
        Assert.True(manager.CoversScope([Company1]));
        Assert.True(manager.CoversScope([Company1, Company2]));
        Assert.False(manager.CoversScope([Company1, Guid.CreateVersion7()]));

        // Âmbito vazio = todas as empresas (um ADMIN): fora do alcance de um gestor.
        Assert.False(manager.CoversScope([]));
    }

    [Fact]
    public void Administrador_alcanca_qualquer_ambito()
    {
        var admin = For(TenantA, [Roles.TenantAdmin]);
        Assert.True(admin.CoversScope([]));
        Assert.True(admin.CoversScope([Company1]));
    }

    [Fact]
    public void Contexto_so_pode_ser_inicializado_uma_vez()
    {
        var context = new RequestContext();
        context.Initialize(Guid.CreateVersion7(), Guid.CreateVersion7(), TenantA, null, new HashSet<string>(), []);
        Assert.Throws<InvalidOperationException>(() =>
            context.Initialize(Guid.CreateVersion7(), Guid.CreateVersion7(), TenantB, null, new HashSet<string>(), []));
    }
}
