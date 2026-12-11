using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Previta.Infrastructure.Persistence;

namespace Previta.IntegrationTests;

/// <summary>
/// API real em memória ligada a uma base de dados PostgreSQL vazia, com as migrations aplicadas pelo mesmo
/// DatabaseMigrator usado pelo job previta-migrator.
/// </summary>
public sealed class ApiFactory(string connectionString) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Previta", connectionString);
        builder.UseSetting("Features:PlatformBootstrapEndpoints", "true");
    }

    public async Task MigrateAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<DatabaseMigrator>().MigrateAsync(CancellationToken.None);
    }
}
