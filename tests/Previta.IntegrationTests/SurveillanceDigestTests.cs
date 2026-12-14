using Microsoft.Extensions.DependencyInjection;
using Previta.Application.Clinical.Surveillance.Digest;
using Previta.Application.Security;

namespace Previta.IntegrationTests;

/// <summary>
/// Resumo semanal ao RH: cada destinatário recebe os exames vencidos, a vencer e em falta das suas empresas, uma
/// vez por semana, e nada quando não há nada a reportar. Corre como o worker: um âmbito por tenant.
/// </summary>
[Collection(PostgresTestGroup.Name)]
public sealed class SurveillanceDigestTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Rh_recebe_um_resumo_por_semana_so_das_suas_empresas()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;

        var mine = await TwoTenants.CreateCompanyAsync(env.AdminA, "Empresa do RH", "5000000021");
        var other = await TwoTenants.CreateCompanyAsync(env.AdminA, "Outra Empresa", "5000000022");
        var empty = await TwoTenants.CreateCompanyAsync(env.AdminA, "Empresa Vazia", "5000000023");
        await TwoTenants.CreateWorkerAsync(env.AdminA, mine, "Ana Sem Exame", "BI-21");
        await TwoTenants.CreateWorkerAsync(env.AdminA, other, "Carla Doutra Empresa", "BI-22");
        await TwoTenants.CreateWorkerAsync(env.AdminB, await TwoTenants.CreateCompanyAsync(env.AdminB, "Empresa B", "5000000024"), "Bruno Do Tenant B", "BI-23");

        await TwoTenants.AddMemberAsync(env.AdminA, "rh@a.test", ["HR_MANAGER"], [mine]);
        await TwoTenants.AddMemberAsync(env.AdminA, "gestor@a.test", ["COMPANY_ADMIN"], [mine, other, empty]);
        await TwoTenants.AddMemberAsync(env.AdminA, "rh-vazia@a.test", ["HR_MANAGER"], [empty]);
        await TwoTenants.AddMemberAsync(env.AdminA, "medico@a.test", ["OCCUPATIONAL_DOCTOR"]);

        var monday = new DateTimeOffset(2026, 12, 14, 7, 0, 0, TimeSpan.FromHours(1));
        Assert.Equal(2, await RunAsync(env.Factory, env.TenantA, monday));

        var sent = env.Factory.Digests.Sent;
        var mineDigest = Assert.Single(sent, e => e.To == "rh@a.test");
        Assert.Equal("Tenant A", mineDigest.OrganizationName);
        Assert.Equal(1, mineDigest.Totals.ActiveWorkers);
        Assert.Equal(1, mineDigest.Totals.NeverExamined);
        Assert.Equal(0, mineDigest.Totals.CompliancePercent);
        Assert.Equal("Empresa do RH", Assert.Single(mineDigest.Companies).Name);

        // Várias empresas no âmbito (a vazia não tem trabalhadores e não conta).
        var managerDigest = Assert.Single(sent, e => e.To == "gestor@a.test");
        Assert.Equal(2, managerDigest.Totals.NeverExamined);
        Assert.DoesNotContain(sent, e => e.To is "rh-vazia@a.test" or "medico@a.test" or "admin@a.test");
        Assert.DoesNotContain(sent, e => e.Companies.Any(c => c.Name == "Empresa B"));

        // Na mesma semana não repete (mesmo noutro dia); na semana seguinte volta a enviar.
        Assert.Equal(0, await RunAsync(env.Factory, env.TenantA, monday.AddDays(3)));
        Assert.Equal(2, await RunAsync(env.Factory, env.TenantA, monday.AddDays(7)));

        // O tenant B não tem RH: não envia nada.
        Assert.Equal(0, await RunAsync(env.Factory, env.TenantB, monday));
    }

    private static async Task<int> RunAsync(ApiFactory factory, Guid tenantId, DateTimeOffset now)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<RequestContext>().Initialize(
            Guid.Empty,
            Guid.Empty,
            tenantId,
            null,
            new HashSet<string>(StringComparer.Ordinal),
            []);
        var organization = await TenantNameAsync(factory, tenantId);
        return await scope.ServiceProvider.GetRequiredService<SendSurveillanceDigests>().RunAsync(organization, now, Ct);
    }

    private static async Task<string> TenantNameAsync(ApiFactory factory, Guid tenantId)
    {
        await using var db = factory.CreateAdminDbContext();
        return (await db.Tenants.FindAsync([tenantId], Ct))!.Name;
    }
}
