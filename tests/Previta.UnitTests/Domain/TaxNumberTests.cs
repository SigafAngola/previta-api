using Previta.Domain.Organization.Companies;

namespace Previta.UnitTests.Domain;

public sealed class TaxNumberTests
{
    [Theory]
    [InlineData(" 5417abc123 ", "5417ABC123")]
    [InlineData("12345", "12345")]
    public void Normaliza_para_maiusculas_sem_espacos(string input, string expected)
    {
        Assert.Equal(expected, TaxNumber.Create(input).Value.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("1234")]
    [InlineData("123456789012345678901")]
    [InlineData("5417-000")]
    public void Valores_invalidos_falham_com_codigo_estavel(string? input)
    {
        var result = TaxNumber.Create(input);

        Assert.Equal(CompanyErrors.TaxNumberInvalid, result.Error);
    }

    [Fact]
    public void Igualdade_por_valor()
    {
        Assert.Equal(TaxNumber.Create("abc12345").Value, TaxNumber.Create("ABC12345").Value);
    }
}
