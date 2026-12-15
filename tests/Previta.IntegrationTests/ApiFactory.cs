using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Previta.Application.Clinical.Surveillance.Ports;
using Previta.Application.Identity;
using Previta.Application.Identity.Ports;
using Previta.Application.Platform.Onboarding.Ports;
using Previta.Application.Security;
using Previta.Infrastructure;
using Previta.Infrastructure.Identity;
using Previta.Infrastructure.Persistence;

namespace Previta.IntegrationTests;

/// <summary>
/// API real em memória ligada a uma base PostgreSQL vazia. As migrations e o seed do administrador correm com o
/// utilizador de administração (como o job previta-migrator); a API usa o utilizador da aplicação.
/// </summary>
public sealed class ApiFactory(TestDatabase database, int authPermitPerMinute = 1000, string resendCooldown = "00:00:00") : WebApplicationFactory<Program>
{
    public const string AdminEmail = "admin@previta.test";
    public const string AdminPassword = "Admin-Password-123!";
    public const string MemberPassword = "Member-Password-123!";
    public string ProofStoragePath { get; } = Path.Combine(Path.GetTempPath(), "previta-test-proofs", Guid.CreateVersion7().ToString("N"));

    public TestDatabase Database => database;

    /// <summary>Emails de identidade "enviados" pela API (substitui a fila e o SMTP).</summary>
    public CapturingIdentityEmails Emails { get; } = new();

    public CapturingWelcomeEmails Welcome { get; } = new();

    public CapturingSurveillanceDigestEmails Digests { get; } = new();

    public CapturingReportEmails Reports { get; } = new();

    /// <summary>Serviços extra para um teste (ex.: consumidores de eventos de domínio). Definir antes do primeiro pedido.</summary>
    public Action<IServiceCollection>? ConfigureTestServices { get; set; }

    /// <summary>Configuração extra para um teste (ex.: Database:MigrateOnStartup). Definir antes do primeiro pedido.</summary>
    public Dictionary<string, string> Settings { get; } = new(StringComparer.Ordinal);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Previta", database.AppConnectionString);
        builder.UseSetting("Auth:Jwt:SigningKey", "integration-tests-signing-key-0123456789abcdef");
        builder.UseSetting("RateLimiting:AuthPermitPerMinute", authPermitPerMinute.ToString(System.Globalization.CultureInfo.InvariantCulture));
        builder.UseSetting("RateLimiting:PasswordResetPermitPerMinute", authPermitPerMinute.ToString(System.Globalization.CultureInfo.InvariantCulture));
        builder.UseSetting("Auth:PasswordReset:ResendCooldown", resendCooldown);
        builder.UseSetting("Billing:ProofStoragePath", ProofStoragePath);
        // Os testes criam organizações pelo registo público; RegistrationTests confirma que, desligado, a rota não existe.
        builder.UseSetting("Auth:PublicRegistrationEnabled", "true");
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IIdentityEmails>(Emails);
            services.AddSingleton<IWelcomeEmails>(Welcome);
            services.AddSingleton<ISurveillanceDigestEmails>(Digests);
            services.AddSingleton<Previta.Application.Reports.Ports.IReportEmails>(Reports);
            ConfigureTestServices?.Invoke(services);
        });
        foreach (var (key, value) in Settings)
        {
            builder.UseSetting(key, value);
        }
    }

    public async Task MigrateAsync()
    {
        await using var db = CreateAdminDbContext();
        await db.Database.MigrateAsync();
        var seeder = new BootstrapSeeder(db, new Argon2PasswordHasher(), new AuthOptions(), NullLogger<BootstrapSeeder>.Instance);
        await seeder.SeedAsync(AdminEmail, AdminPassword, CancellationToken.None);
    }

    public PrevitaDbContext CreateAdminDbContext()
    {
        var options = new DbContextOptionsBuilder<PrevitaDbContext>();
        DependencyInjection.ConfigureDbContext(options, database.AdminConnectionString);
        return new PrevitaDbContext(options.Options, new RequestContext());
    }

    public async Task<HttpClient> LoginAsync(string email, string password, Guid? tenantId = null)
    {
        var tokens = await LoginForTokensAsync(email, password);
        return ClientWithToken(tokens.GetProperty("accessToken").GetString()!, tenantId);
    }

    public async Task<JsonElement> LoginForTokensAsync(string email, string password)
    {
        var response = await CreateClient().PostAsJsonAsync("/api/v1/auth/login", new { email, password });
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public HttpClient ClientWithToken(string accessToken, Guid? tenantId = null)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        if (tenantId is { } t)
        {
            client.DefaultRequestHeaders.Add("X-Tenant-Id", t.ToString());
        }

        return client;
    }

    /// <summary>Regista uma organização pelo endpoint público (o registante fica ADMIN) e devolve o id do tenant.</summary>
    public async Task<Guid> RegisterOrganizationAsync(string organizationName, string adminEmail)
        => await RegisterOrganizationAsync(organizationName, adminEmail, activateForOperations: true);

    public async Task<Guid> RegisterOrganizationAsync(string organizationName, string adminEmail, bool activateForOperations)
    {
        await EnsurePricingAsync();

        var response = await CreateClient().PostAsJsonAsync("/api/v1/auth/register", new
        {
            organizationName,
            displayName = "Admin " + organizationName,
            email = adminEmail,
            password = MemberPassword,
        });
        response.EnsureSuccessStatusCode();
        var tokens = await response.Content.ReadFromJsonAsync<JsonElement>();
        using var client = ClientWithToken(tokens.GetProperty("accessToken").GetString()!);
        var me = await client.GetFromJsonAsync<JsonElement>("/api/v1/auth/me");
        var tenantId = me.GetProperty("memberships")[0].GetProperty("tenantId").GetGuid();
        if (activateForOperations)
        {
            await TwoTenants.LicenseTestSupport.ActivateAsync(client, "/api/v1/billing/organization/licenses");
        }

        return tenantId;
    }

    private bool _pricingSet;

    /// <summary>
    /// Tabela de preços (uma vez por base de dados): o registo de empresas exige-a. Quem a define é o administrador
    /// inicial, que é PLATFORM_SUPER_ADMIN.
    /// </summary>
    public async Task EnsurePricingAsync()
    {
        if (_pricingSet)
        {
            return;
        }

        using var platform = await LoginAsync(AdminEmail, AdminPassword);
        await Companies.SetPricingAsync(platform);
        _pricingSet = true;
    }

    /// <summary>Cria um tenant com um TENANT_ADMIN pela API de plataforma e devolve o id do tenant.</summary>
    public async Task<Guid> CreateTenantWithAdminAsync(HttpClient platformAdmin, string code, string adminEmail)
    {
        ArgumentNullException.ThrowIfNull(platformAdmin);
        var tenant = await platformAdmin.PostAsJsonAsync("/api/v1/platform/tenants", new { name = "Tenant " + code, code });
        tenant.EnsureSuccessStatusCode();
        var tenantId = (await tenant.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var member = await platformAdmin.PostAsJsonAsync($"/api/v1/platform/tenants/{tenantId}/members", new
        {
            email = adminEmail,
            displayName = "Admin " + code,
            initialPassword = MemberPassword,
            roles = new[] { "TENANT_ADMIN" },
        });
        member.EnsureSuccessStatusCode();

        // A organização nasce suspensa: o seu administrador submete e aprova a licença da organização.
        using var admin = await LoginAsync(adminEmail, MemberPassword, tenantId);
        await TwoTenants.LicenseTestSupport.ActivateAsync(admin, "/api/v1/billing/organization/licenses");
        return tenantId;
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();

        // Cada teste usa uma base nova: sem isto, as ligações inactivas de cada pool somam-se até esgotar o PostgreSQL.
        foreach (var connectionString in new[] { database.AppConnectionString, database.AdminConnectionString })
        {
            await using var connection = new Npgsql.NpgsqlConnection(connectionString);
            Npgsql.NpgsqlConnection.ClearPool(connection);
        }

        if (Directory.Exists(ProofStoragePath))
        {
            Directory.Delete(ProofStoragePath, recursive: true);
        }
    }
}

public sealed class CapturingIdentityEmails : IIdentityEmails
{
    private readonly System.Collections.Concurrent.ConcurrentQueue<PasswordResetCodeEmail> _codes = new();
    private readonly System.Collections.Concurrent.ConcurrentQueue<PasswordChangedEmail> _changed = new();

    public IReadOnlyList<PasswordResetCodeEmail> Codes => [.. _codes];

    public IReadOnlyList<PasswordChangedEmail> Changed => [.. _changed];

    public Task SendPasswordResetCodeAsync(PasswordResetCodeEmail email, CancellationToken cancellationToken)
    {
        _codes.Enqueue(email);
        return Task.CompletedTask;
    }

    public Task SendPasswordChangedAsync(PasswordChangedEmail email, CancellationToken cancellationToken)
    {
        _changed.Enqueue(email);
        return Task.CompletedTask;
    }
}

public sealed class CapturingWelcomeEmails : IWelcomeEmails
{
    private readonly System.Collections.Concurrent.ConcurrentQueue<CompanyWelcomeEmail> _companies = new();
    private readonly System.Collections.Concurrent.ConcurrentQueue<UserWelcomeEmail> _users = new();

    public IReadOnlyList<CompanyWelcomeEmail> Companies => [.. _companies];

    public IReadOnlyList<UserWelcomeEmail> Users => [.. _users];

    public Task SendCompanyWelcomeAsync(CompanyWelcomeEmail email, CancellationToken cancellationToken)
    {
        _companies.Enqueue(email);
        return Task.CompletedTask;
    }

    public Task SendUserWelcomeAsync(UserWelcomeEmail email, CancellationToken cancellationToken)
    {
        _users.Enqueue(email);
        return Task.CompletedTask;
    }
}

public sealed class CapturingSurveillanceDigestEmails : ISurveillanceDigestEmails
{
    private readonly System.Collections.Concurrent.ConcurrentQueue<SurveillanceDigestEmail> _sent = new();

    public IReadOnlyList<SurveillanceDigestEmail> Sent => [.. _sent];

    public Task SendAsync(SurveillanceDigestEmail email, CancellationToken cancellationToken)
    {
        _sent.Enqueue(email);
        return Task.CompletedTask;
    }
}

public sealed class CapturingReportEmails : Previta.Application.Reports.Ports.IReportEmails
{
    private readonly System.Collections.Concurrent.ConcurrentQueue<Previta.Application.Reports.Ports.ReportEmail> _sent = new();

    public IReadOnlyList<Previta.Application.Reports.Ports.ReportEmail> Sent => [.. _sent];

    public Task SendReportAsync(Previta.Application.Reports.Ports.ReportEmail email, CancellationToken cancellationToken)
    {
        _sent.Enqueue(email);
        return Task.CompletedTask;
    }
}
