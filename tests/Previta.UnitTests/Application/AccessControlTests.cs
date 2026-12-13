using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.UnitTests.Application;

/// <summary>Tabela de decisão de autorização (RBAC + ABAC).</summary>
public sealed class AccessControlTests
{
    private static readonly Guid TenantA = Guid.CreateVersion7();
    private static readonly Guid TenantB = Guid.CreateVersion7();
    private static readonly Guid Company1 = Guid.CreateVersion7();
    private static readonly Guid Company2 = Guid.CreateVersion7();

    private static AccessControl For(string? platformRole, Guid? tenant, string[] roles, Guid[]? scope = null)
    {
        var context = new RequestContext();
        var permissions = new HashSet<string>(Roles.PermissionsFor(roles, Roles.Tenant), StringComparer.Ordinal);
        if (platformRole is not null)
        {
            permissions.UnionWith(Roles.Platform[platformRole]);
        }

        context.Initialize(Guid.CreateVersion7(), Guid.CreateVersion7(), platformRole, tenant, tenant is null ? null : Guid.CreateVersion7(), permissions, scope ?? []);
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
    public void Sem_tenant_activo_e_negado_mesmo_com_papel_de_plataforma()
    {
        var decision = For(Roles.PlatformSuperAdmin, null, []).CanInTenant(Permissions.CompaniesRead);
        Assert.False(decision.Allowed);
        Assert.Equal("sem tenant activo", decision.Reason);
    }

    [Theory]
    [InlineData(Roles.TenantAdmin, Permissions.CompaniesManage, true)]
    [InlineData(Roles.HrManager, Permissions.CompaniesRead, true)]
    [InlineData(Roles.HrManager, Permissions.CompaniesManage, false)]
    [InlineData(Roles.CompanyAdmin, Permissions.MembersManage, false)]
    [InlineData(Roles.Employee, Permissions.CompaniesRead, false)]
    [InlineData(Roles.TenantAdmin, Permissions.PlatformTenantsManage, false)]
    public void Papel_concede_apenas_as_suas_permissoes(string role, string permission, bool expected)
    {
        Assert.Equal(expected, For(null, TenantA, [role]).CanInTenant(permission).Allowed);
    }

    [Fact]
    public void Recurso_de_outro_tenant_e_negado()
    {
        var decision = For(null, TenantA, [Roles.TenantAdmin]).CanAccessCompany(Permissions.CompaniesRead, TenantB, Company1);
        Assert.False(decision.Allowed);
        Assert.Equal("recurso de outro tenant", decision.Reason);
    }

    [Fact]
    public void Ambito_de_empresas_e_respeitado()
    {
        var access = For(null, TenantA, [Roles.HrManager], [Company1]);
        Assert.True(access.CanAccessCompany(Permissions.CompaniesRead, TenantA, Company1).Allowed);
        Assert.False(access.CanAccessCompany(Permissions.CompaniesRead, TenantA, Company2).Allowed);
    }

    [Fact]
    public void Operacao_de_plataforma_exige_papel_de_plataforma()
    {
        Assert.True(For(Roles.PlatformSuperAdmin, null, []).CanOnPlatform(Permissions.PlatformTenantsManage).Allowed);
        Assert.False(For(Roles.PlatformSupport, null, []).CanOnPlatform(Permissions.PlatformTenantsManage).Allowed);
        Assert.False(For(null, TenantA, [Roles.TenantAdmin]).CanOnPlatform(Permissions.PlatformTenantsManage).Allowed);
    }

    [Fact]
    public void Contexto_so_pode_ser_inicializado_uma_vez()
    {
        var context = new RequestContext();
        context.Initialize(Guid.CreateVersion7(), Guid.CreateVersion7(), null, TenantA, null, new HashSet<string>(), []);
        Assert.Throws<InvalidOperationException>(() =>
            context.Initialize(Guid.CreateVersion7(), Guid.CreateVersion7(), null, TenantB, null, new HashSet<string>(), []));
    }
}
