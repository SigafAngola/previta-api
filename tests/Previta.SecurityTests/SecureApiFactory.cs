using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Previta.SecurityTests;

/// <summary>
/// API com a configuração de produção (endpoints de arranque desligados) e sem base de dados acessível.
/// Acrescenta uma rota de teste que lança uma excepção com dados sensíveis na mensagem.
/// Os logs ficam em memória para verificar que não contêm dados pessoais.
/// </summary>
public sealed class SecureApiFactory : WebApplicationFactory<Program>
{
    public const string SecretInException = "BI-000000000LA042-segredo";
    public const string SigningKey = "security-tests-signing-key-0123456789abcdef";
    public const string FrontendOrigin = "https://app.previta.test";

    public InMemoryLoggerProvider Logs { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
        builder.UseSetting("ConnectionStrings:Previta", "Host=127.0.0.1;Port=1;Database=x;Username=x;Password=x;Timeout=1");
        builder.UseSetting("Auth:Jwt:SigningKey", SigningKey);
        builder.UseSetting("Cors:AllowedOrigins", FrontendOrigin);
        builder.ConfigureLogging(logging => logging.AddProvider(Logs));
        builder.ConfigureServices(services => services.AddSingleton<IStartupFilter, ThrowingEndpointFilter>());
    }

    private sealed class ThrowingEndpointFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            next(app);
            app.Map("/__test/throw", branch => branch.Run(_ => throw new InvalidOperationException(SecretInException)));
        };
    }
}
