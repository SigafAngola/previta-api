using Previta.Domain.Common;

namespace Previta.UnitTests.Domain;

public sealed class ResultTests
{
    [Fact]
    public void Ler_o_valor_de_um_resultado_com_erro_lanca_excepcao()
    {
        Result<int> result = Error.NotFound("X.NOT_FOUND", "Não existe.");

        Assert.True(result.IsFailure);
        Assert.Throws<InvalidOperationException>(() => result.Value);
    }

    [Fact]
    public void Resultado_com_sucesso_devolve_o_valor()
    {
        var result = Result.Success(42);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Error);
        Assert.Equal(42, result.Value);
    }
}
