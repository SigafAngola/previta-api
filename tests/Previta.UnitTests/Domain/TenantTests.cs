using Previta.Domain.Platform.Tenants;

namespace Previta.UnitTests.Domain;

public sealed class TenantTests
{
    [Fact]
    public void Create_com_dados_validos_fica_suspenso_ate_ter_licenca_e_normaliza_o_codigo()
    {
        var result = Tenant.Create(Guid.CreateVersion7(), "  Clínica Luanda  ", "Clinica-Luanda");

        Assert.True(result.IsSuccess);
        Assert.Equal("Clínica Luanda", result.Value.Name);
        Assert.Equal("clinica-luanda", result.Value.Code.Value);
        Assert.Equal(TenantStatus.Suspended, result.Value.Status);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_sem_nome_falha(string? name)
    {
        var result = Tenant.Create(Guid.CreateVersion7(), name, "clinica");

        Assert.True(result.IsFailure);
        Assert.Equal("PLATFORM.TENANT.NAME_INVALID", result.Error!.Code);
    }

    [Fact]
    public void Create_com_nome_demasiado_longo_falha()
    {
        var result = Tenant.Create(Guid.CreateVersion7(), new string('a', Tenant.NameMaxLength + 1), "clinica");

        Assert.Equal("PLATFORM.TENANT.NAME_INVALID", result.Error!.Code);
    }

    [Fact]
    public void Create_com_id_vazio_lanca_excepcao()
    {
        Assert.Throws<ArgumentException>(() => Tenant.Create(Guid.Empty, "Clínica", "clinica"));
    }

    [Fact]
    public void Suspend_e_Reactivate_respeitam_o_estado()
    {
        var tenant = Tenant.Create(Guid.CreateVersion7(), "Clínica", "clinica").Value;
        Assert.True(tenant.Reactivate().IsSuccess);

        Assert.True(tenant.Suspend().IsSuccess);
        Assert.Equal(TenantStatus.Suspended, tenant.Status);
        Assert.Equal(TenantErrors.AlreadySuspended, tenant.Suspend().Error);

        Assert.True(tenant.Reactivate().IsSuccess);
        Assert.Equal(TenantStatus.Active, tenant.Status);
        Assert.Equal(TenantErrors.NotSuspended, tenant.Reactivate().Error);
    }
}
