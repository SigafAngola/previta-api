using Previta.Domain.Identity;
using Previta.Domain.Organization.Companies;
using Previta.Domain.Platform.Tenants;

namespace Previta.UnitTests.Domain;

/// <summary>Alterações administrativas dos agregados: nome, estado, papéis e revogação.</summary>
public sealed class AdministrationTests
{
    [Fact]
    public void Tenant_muda_de_nome_e_rejeita_nome_vazio()
    {
        var tenant = Tenant.Create(Guid.CreateVersion7(), "Clínica", "clinica").Value;

        Assert.True(tenant.Rename("  Clínica Central  ").IsSuccess);
        Assert.Equal("Clínica Central", tenant.Name);
        Assert.Equal(TenantErrors.NameInvalid, tenant.Rename(" ").Error);
    }

    [Fact]
    public void Tenant_suspende_e_reactiva_com_eventos()
    {
        // Um tenant novo nasce suspenso até ter licença de organização; activa-se primeiro.
        var tenant = Tenant.Create(Guid.CreateVersion7(), "Clínica", "clinica").Value;
        Assert.True(tenant.Reactivate().IsSuccess);
        tenant.ClearDomainEvents();

        Assert.True(tenant.Suspend().IsSuccess);
        Assert.Equal(TenantErrors.AlreadySuspended, tenant.Suspend().Error);
        Assert.True(tenant.Reactivate().IsSuccess);
        Assert.Equal(TenantErrors.NotSuspended, tenant.Reactivate().Error);

        Assert.Collection(
            tenant.DomainEvents,
            e => Assert.IsType<TenantSuspended>(e),
            e => Assert.IsType<TenantReactivated>(e));
    }

    [Fact]
    public void Empresa_desactiva_e_reactiva_sem_repetir()
    {
        var company = ActiveCompany();
        company.ClearDomainEvents();

        Assert.True(company.Deactivate().IsSuccess);
        Assert.Equal(CompanyStatus.Inactive, company.Status);
        Assert.Equal(CompanyErrors.AlreadyInactive, company.Deactivate().Error);
        Assert.True(company.Activate().IsSuccess);
        Assert.Equal(CompanyErrors.AlreadyActive, company.Activate().Error);

        Assert.Collection(
            company.DomainEvents,
            e => Assert.IsType<CompanyDeactivated>(e),
            e => Assert.IsType<CompanyActivated>(e));
    }

    [Fact]
    public void Empresa_muda_de_nome_mas_nao_aceita_nome_vazio()
    {
        var company = Company.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), "Empresa", "5417000000").Value;

        Assert.True(company.Rename("Empresa SA").IsSuccess);
        Assert.Equal("Empresa SA", company.Name);
        Assert.Equal(CompanyErrors.NameInvalid, company.Rename(null).Error);
    }

    [Fact]
    public void Membership_muda_papel_e_ambito_e_regista_evento()
    {
        var membership = Membership.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), [Roles.OccupationalTechnician], []).Value;
        membership.ClearDomainEvents();
        var company = Guid.CreateVersion7();

        Assert.True(membership.ChangeAccess(["company_admin"], [company, company]).IsSuccess);

        Assert.Equal([Roles.CompanyAdmin], membership.Roles);
        Assert.Equal([company], membership.CompanyScope);
        Assert.IsType<MembershipAccessChanged>(Assert.Single(membership.DomainEvents));
    }

    [Fact]
    public void Membership_revogada_nao_volta_a_mudar()
    {
        var membership = Membership.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), [Roles.OccupationalTechnician], []).Value;

        Assert.True(membership.Revoke().IsSuccess);

        Assert.Equal(MembershipStatus.Revoked, membership.Status);
        Assert.Equal(IdentityErrors.MembershipRevoked, membership.Revoke().Error);
        Assert.Equal(IdentityErrors.MembershipRevoked, membership.ChangeAccess([Roles.OccupationalTechnician], []).Error);
    }

    [Fact]
    public void Membership_rejeita_papel_desconhecido_e_nao_muda()
    {
        var membership = Membership.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), [Roles.OccupationalTechnician], []).Value;

        Assert.Equal(IdentityErrors.UnknownRole, membership.ChangeAccess(["NAO_EXISTE"], []).Error);
        Assert.Equal([Roles.OccupationalTechnician], membership.Roles);
    }

    [Fact]
    public void Admin_nao_tem_ambito_e_gestor_tem_sempre()
    {
        var company = Guid.CreateVersion7();
        Membership Create(string role, Guid[] scope) =>
            Membership.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), [role], scope).Value;

        Assert.Equal(IdentityErrors.AdminScopeNotAllowed, Membership.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), [Roles.TenantAdmin], [company]).Error);
        Assert.Equal(IdentityErrors.ManagerScopeRequired, Membership.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), [Roles.CompanyAdmin], []).Error);
        Assert.Empty(Create(Roles.TenantAdmin, []).CompanyScope);
        Assert.Equal([company], Create(Roles.CompanyAdmin, [company]).CompanyScope);

        // Também ao mudar: um USER com âmbito não passa a ADMIN sem limpar o âmbito.
        var user = Create(Roles.OccupationalTechnician, [company]);
        Assert.Equal(IdentityErrors.AdminScopeNotAllowed, user.ChangeAccess([Roles.TenantAdmin], [company]).Error);
        Assert.Equal([Roles.OccupationalTechnician], user.Roles);
    }

    [Fact]
    public void Membership_tem_um_unico_papel()
    {
        var result = Membership.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), [Roles.TenantAdmin, Roles.OccupationalTechnician], []);
        Assert.Equal(IdentityErrors.SingleRole, result.Error);
    }

    [Fact]
    public void Limite_de_trabalhadores_controla_admissoes()
    {
        var company = ActiveCompany();
        Assert.True(company.SetWorkerLimit(2).IsSuccess);

        Assert.True(company.AdmitWorker().IsSuccess);
        Assert.True(company.AdmitWorker().IsSuccess);
        Assert.Equal(CompanyErrors.WorkerLimitReached, company.AdmitWorker().Error);
        Assert.Equal(2, company.ActiveWorkers);

        Assert.Equal(CompanyErrors.WorkerLimitBelowActive, company.SetWorkerLimit(1).Error);
        company.ReleaseWorker();
        Assert.True(company.AdmitWorker().IsSuccess);

        Assert.True(company.SetWorkerLimit(null).IsSuccess);
        Assert.True(company.AdmitWorker().IsSuccess);
        Assert.Equal(3, company.ActiveWorkers);
        Assert.Equal(CompanyErrors.WorkerLimitInvalid, company.SetWorkerLimit(-1).Error);
    }

    [Fact]
    public void Empresa_inactiva_nao_admite_trabalhadores()
    {
        var company = ActiveCompany();
        Assert.True(company.Deactivate().IsSuccess);

        Assert.Equal(CompanyErrors.Inactive, company.AdmitWorker().Error);
    }

    /// <summary>Empresa criada e activada (uma empresa nova nasce inactiva até ter licença).</summary>
    private static Company ActiveCompany()
    {
        var company = Company.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), "Empresa", "5417000000").Value;
        Assert.True(company.Activate().IsSuccess);
        return company;
    }
}
