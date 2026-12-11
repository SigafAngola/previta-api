using Previta.Domain.Platform.Tenants;

namespace Previta.UnitTests.Domain;

public sealed class TenantCodeTests
{
    [Theory]
    [InlineData("abc")]
    [InlineData("clinica-luanda-2")]
    [InlineData("a1b")]
    public void Codigos_validos_sao_aceites(string value)
    {
        Assert.True(TenantCode.Create(value).IsSuccess);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("ab")]
    [InlineData("-abc")]
    [InlineData("abc-")]
    [InlineData("ab c")]
    [InlineData("clínica")]
    [InlineData("abc_def")]
    public void Codigos_invalidos_sao_rejeitados(string? value)
    {
        var result = TenantCode.Create(value);

        Assert.True(result.IsFailure);
        Assert.Equal("PLATFORM.TENANT.CODE_INVALID", result.Error!.Code);
    }

    [Fact]
    public void Codigo_com_mais_de_63_caracteres_e_rejeitado()
    {
        Assert.True(TenantCode.Create(new string('a', TenantCode.MaxLength + 1)).IsFailure);
        Assert.True(TenantCode.Create(new string('a', TenantCode.MaxLength)).IsSuccess);
    }
}
