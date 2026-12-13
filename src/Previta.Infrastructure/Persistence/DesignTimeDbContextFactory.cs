using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Previta.Application.Security;

namespace Previta.Infrastructure.Persistence;

/// <summary>
/// Usado apenas pelo <c>dotnet ef</c> para gerar migrations; não abre ligação à base de dados.
/// </summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<PrevitaDbContext>
{
    public PrevitaDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<PrevitaDbContext>();
        DependencyInjection.ConfigureDbContext(options, "Host=localhost;Database=previta_design");
        return new PrevitaDbContext(options.Options, new RequestContext());
    }
}
