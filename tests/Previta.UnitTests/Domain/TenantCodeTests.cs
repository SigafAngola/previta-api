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

    [Theory]
    [InlineData("Clínica São João", "clinica-sao-joao-ab12")]
    [InlineData("  AÇÚCAR & Companhia, Lda.  ", "acucar-companhia-lda-ab12")]
    [InlineData("!!!", "org-ab12")]
    [InlineData(null, "org-ab12")]
    public void Codigo_derivado_do_nome_e_um_slug_valido(string? name, string expected)
    {
        var code = TenantCode.FromName(name, "ab12");

        Assert.Equal(expected, code.Value);
    }

    [Fact]
    public void Codigo_derivado_de_nome_longo_respeita_o_tamanho_maximo()
    {
        var code = TenantCode.FromName(new string('a', 200), "ab12");

        Assert.Equal(TenantCode.MaxLength, code.Value.Length);
        Assert.EndsWith("-ab12", code.Value, StringComparison.Ordinal);
    }
}
