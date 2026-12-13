using Previta.Application.Common;

namespace Previta.UnitTests.Application;

public sealed class PagingTests
{
    private static readonly SortOptions Options = new(new HashSet<string>(StringComparer.Ordinal) { "name", "createdAt" }, "name");

    [Fact]
    public void Valores_por_omissao()
    {
        var page = PageRequest.Create(null, null, null, "  ", Options).Value;
        Assert.Equal(1, page.Page);
        Assert.Equal(20, page.PageSize);
        Assert.Equal(new SortSpec("name", false), page.Sort);
        Assert.Null(page.Search);
    }

    [Fact]
    public void Ordenacao_descendente_e_insensivel_a_maiusculas()
    {
        Assert.Equal(new SortSpec("createdAt", true), PageRequest.Create(2, 50, "-CREATEDAT", null, Options).Value.Sort);
    }

    [Theory]
    [InlineData(0, 20, null, "PAGING.INVALID_PAGE")]
    [InlineData(1, 0, null, "PAGING.INVALID_PAGE_SIZE")]
    [InlineData(1, 101, null, "PAGING.INVALID_PAGE_SIZE")]
    [InlineData(1, 20, "passwordHash", "PAGING.INVALID_SORT")]
    public void Valores_invalidos_sao_rejeitados(int page, int size, string? sort, string code)
    {
        Assert.Equal(code, PageRequest.Create(page, size, sort, null, Options).Error!.Code);
    }

    [Fact]
    public void Total_de_paginas_e_pagina_seguinte()
    {
        var result = new PagedResult<int>([1, 2], 1, 2, 5);
        Assert.Equal(3, result.TotalPages);
        Assert.True(result.HasNextPage);
    }
}
