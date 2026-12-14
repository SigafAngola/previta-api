using Microsoft.Extensions.Configuration;
using Previta.Infrastructure.Persistence;

namespace Previta.UnitTests.Infrastructure;

public sealed class DatabaseStartupTests
{
    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("false", false)]
    [InlineData("True", true)]
    [InlineData(" true ", true)]
    public void Migrations_no_arranque_so_com_true(string? value, bool expected)
    {
        Assert.Equal(expected, DatabaseStartup.IsEnabled(Config(value)));
    }

    [Fact]
    public void Valor_invalido_impede_o_arranque()
    {
        Assert.Throws<InvalidOperationException>(() => DatabaseStartup.IsEnabled(Config("1")));
    }

    [Fact]
    public async Task Ligado_sem_ligacao_do_dono_falha_com_mensagem_clara()
    {
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new EmptyServices().MigrateOnStartupAsync(Config("true"), TestContext.Current.CancellationToken));

        Assert.Contains("PrevitaMigrations", error.Message, StringComparison.Ordinal);
    }

    private static IConfiguration Config(string? value) =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { [DatabaseStartup.MigrateOnStartupKey] = value }).Build();

    private sealed class EmptyServices : IServiceProvider
    {
        public object? GetService(Type serviceType) => null;
    }
}
