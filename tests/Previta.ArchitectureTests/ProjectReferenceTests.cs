using System.Xml.Linq;

namespace Previta.ArchitectureTests;

/// <summary>
/// Verifica as referências entre projectos directamente nos .csproj, além das dependências de tipos.
/// </summary>
public sealed class ProjectReferenceTests
{
    public static TheoryData<string, string[]> AllowedReferences => new()
    {
        { "Previta.Domain", [] },
        { "Previta.Application", ["Previta.Domain"] },
        { "Previta.Infrastructure", ["Previta.Application"] },
        { "Previta.Api", ["Previta.Application", "Previta.Infrastructure"] },
        { "Previta.Worker", ["Previta.Application", "Previta.Infrastructure"] },
        { "Previta.Migrator", ["Previta.Infrastructure"] },
    };

    [Theory]
    [MemberData(nameof(AllowedReferences))]
    public void Projecto_so_referencia_camadas_permitidas(string project, string[] allowed)
    {
        var path = Path.Combine(FindRepositoryRoot(), "src", project, project + ".csproj");
        var references = XDocument.Load(path)
            .Descendants("ProjectReference")
            .Select(e => Path.GetFileNameWithoutExtension(e.Attribute("Include")!.Value.Replace('\\', '/')))
            .Order(StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(allowed.Order(StringComparer.Ordinal), references);
    }

    [Fact]
    public void Domain_nao_tem_pacotes_nuget()
    {
        var path = Path.Combine(FindRepositoryRoot(), "src", "Previta.Domain", "Previta.Domain.csproj");
        Assert.Empty(XDocument.Load(path).Descendants("PackageReference"));
    }

    private static string FindRepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Previta.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Raiz do repositório não encontrada.");
    }
}
