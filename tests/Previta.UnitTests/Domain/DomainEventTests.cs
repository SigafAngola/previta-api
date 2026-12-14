using Previta.Domain.Identity;
using Previta.Domain.Organization.Companies;
using Previta.Domain.Platform.Tenants;

namespace Previta.UnitTests.Domain;

/// <summary>Os agregados registam um evento de domínio quando um facto relevante acontece.</summary>
public sealed class DomainEventTests
{
    [Fact]
    public void Tenant_criado_regista_TenantRegistered()
    {
        var tenant = Tenant.Create(Guid.CreateVersion7(), "Clínica", "Clinica").Value;

        var registered = Assert.IsType<TenantRegistered>(Assert.Single(tenant.DomainEvents));
        Assert.Equal((tenant.Id, "clinica"), (registered.TenantId, registered.Code));
        Assert.Equal(7, registered.EventId.Version);
    }

    [Fact]
    public void Empresa_criada_regista_CompanyRegistered()
    {
        var tenantId = Guid.CreateVersion7();
        var company = Company.Create(Guid.CreateVersion7(), tenantId, "Empresa", "5417000000").Value;

        var registered = Assert.IsType<CompanyRegistered>(Assert.Single(company.DomainEvents));
        Assert.Equal((company.Id, tenantId), (registered.CompanyId, registered.TenantId));
    }

    [Fact]
    public void Utilizador_e_membership_registam_eventos_sem_dados_pessoais()
    {
        var user = User.Create(Guid.CreateVersion7(), "ana@previta.ao", "Ana", "hash").Value;
        var membership = Membership.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), user.Id, ["occupational_technician"], []).Value;

        Assert.Equal(user.Id, Assert.IsType<UserRegistered>(Assert.Single(user.DomainEvents)).UserId);
        var granted = Assert.IsType<MembershipGranted>(Assert.Single(membership.DomainEvents));
        Assert.Equal([Roles.OccupationalTechnician], granted.Roles);
    }

    [Fact]
    public void Limpar_eventos_esvazia_a_lista()
    {
        var tenant = Tenant.Create(Guid.CreateVersion7(), "Clínica", "clinica").Value;

        tenant.ClearDomainEvents();

        Assert.Empty(tenant.DomainEvents);
    }
}
