using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Previta.IntegrationTests;

/// <summary>
/// Painel de estatísticas: números da organização activa, limitados ao âmbito de empresas de quem consulta, com as
/// secções de utilizadores e de erros só para quem tem a permissão respectiva.
/// </summary>
[Collection(PostgresTestGroup.Name)]
public sealed class StatisticsTests(PostgresFixture postgres)
{
    private const string Overview = "/api/v1/statistics/overview";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Admin_ve_os_numeros_de_toda_a_organizacao()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        var north = await TwoTenants.CreateCompanyAsync(env.AdminA, "Norte", "5000000001");
        var south = await TwoTenants.CreateCompanyAsync(env.AdminA, "Sul", "5000000002");
        var closed = await TwoTenants.CreateCompanyAsync(env.AdminA, "Fechada", "5000000003");
        (await env.AdminA.PutAsJsonAsync($"/api/v1/companies/{north}/worker-limit", new { maxWorkers = 2 }, Ct)).EnsureSuccessStatusCode();
        await TwoTenants.CreateWorkerAsync(env.AdminA, north, "Ana");
        await TwoTenants.CreateWorkerAsync(env.AdminA, north, "Bruno");
        var leaving = await TwoTenants.CreateWorkerAsync(env.AdminA, south, "Carla");
        await PostAsync(env.AdminA, $"/api/v1/workers/{leaving}/deactivate");
        await PostAsync(env.AdminA, $"/api/v1/companies/{closed}/deactivate");
        await TwoTenants.AddMemberAsync(env.AdminA, "gestor@a.test", ["COMPANY_ADMIN"], [north]);
        await env.AdminA.GetAsync($"/api/v1/companies/{Guid.CreateVersion7()}", Ct);

        // Dados de outra organização nunca entram nas contas.
        var other = await TwoTenants.CreateCompanyAsync(env.AdminB, "Outra", "5000000009");
        await TwoTenants.CreateWorkerAsync(env.AdminB, other, "Duarte");

        var stats = await env.AdminA.GetFromJsonAsync<JsonElement>(Overview, Ct);

        Assert.False(stats.GetProperty("scoped").GetBoolean());
        var companies = stats.GetProperty("companies");
        Assert.Equal(3, companies.GetProperty("total").GetInt32());
        Assert.Equal(2, companies.GetProperty("active").GetInt32());
        Assert.Equal(1, companies.GetProperty("inactive").GetInt32());
        Assert.Equal(1, companies.GetProperty("withLimit").GetInt32());
        Assert.Equal(1, companies.GetProperty("atLimit").GetInt32());

        var workers = stats.GetProperty("workers");
        Assert.Equal(3, workers.GetProperty("total").GetInt32());
        Assert.Equal(2, workers.GetProperty("active").GetInt32());
        Assert.Equal(1, workers.GetProperty("inactive").GetInt32());
        Assert.Equal(2, workers.GetProperty("limitedCapacity").GetInt32());
        Assert.Equal(2, workers.GetProperty("limitedActive").GetInt32());

        // 12 meses seguidos, o último é o actual e tem as três admissões.
        var admissions = stats.GetProperty("admissions").EnumerateArray().ToList();
        Assert.Equal(12, admissions.Count);
        var thisMonth = DateTime.UtcNow;
        Assert.Equal($"{thisMonth:yyyy-MM}-01", admissions[^1].GetProperty("month").GetString());
        Assert.Equal(3, admissions[^1].GetProperty("count").GetInt32());
        Assert.Equal(3, admissions.Sum(a => a.GetProperty("count").GetInt32()));

        var capacity = stats.GetProperty("capacity").EnumerateArray().ToList();
        Assert.Equal(["Norte", "Sul"], capacity.Select(c => c.GetProperty("name").GetString()));
        Assert.Equal(2, capacity[0].GetProperty("maxWorkers").GetInt32());
        Assert.Equal(JsonValueKind.Null, capacity[1].GetProperty("maxWorkers").ValueKind);

        var titles = stats.GetProperty("jobTitles");
        var top = Assert.Single(titles.GetProperty("top").EnumerateArray());
        Assert.Equal("Operário", top.GetProperty("name").GetString());
        Assert.Equal(2, top.GetProperty("count").GetInt32());

        var members = stats.GetProperty("members");
        Assert.Equal(2, members.GetProperty("active").GetInt32());
        Assert.Equal(
            [
                ("TENANT_ADMIN", 1), ("COMPANY_ADMIN", 1), ("HR_MANAGER", 0), ("OCCUPATIONAL_DOCTOR", 0), ("NURSE", 0),
                ("OCCUPATIONAL_TECHNICIAN", 0), ("RECEPTIONIST", 0), ("LABORATORY_TECHNICIAN", 0), ("EMPLOYEE", 0), ("AUDITOR", 0),
            ],
            members.GetProperty("byRole").EnumerateArray().Select(r => (r.GetProperty("name").GetString(), r.GetProperty("count").GetInt32())));

        var errors = stats.GetProperty("errors");
        var daily = errors.GetProperty("daily").EnumerateArray().ToList();
        Assert.Equal(30, daily.Count);
        Assert.Equal($"{thisMonth:yyyy-MM-dd}", daily[^1].GetProperty("day").GetString());
        Assert.True(errors.GetProperty("clientErrors").GetInt32() >= 1);
        Assert.Contains(errors.GetProperty("topCodes").EnumerateArray(), c => c.GetProperty("name").GetString() == "ORG.COMPANY.NOT_FOUND");
    }

    [Fact]
    public async Task Gestor_so_conta_as_suas_empresas_e_nao_ve_erros()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        var mine = await TwoTenants.CreateCompanyAsync(env.AdminA, "Minha", "5000000001");
        var notMine = await TwoTenants.CreateCompanyAsync(env.AdminA, "Alheia", "5000000002");
        await TwoTenants.CreateWorkerAsync(env.AdminA, mine, "Ana");
        await TwoTenants.CreateWorkerAsync(env.AdminA, notMine, "Bruno");
        await TwoTenants.CreateWorkerAsync(env.AdminA, notMine, "Carla");
        await TwoTenants.AddMemberAsync(env.AdminA, "gestor@a.test", ["COMPANY_ADMIN"], [mine]);
        await TwoTenants.AddMemberAsync(env.AdminA, "colega@a.test", ["OCCUPATIONAL_TECHNICIAN"], [mine]);
        await TwoTenants.AddMemberAsync(env.AdminA, "outro@a.test", ["OCCUPATIONAL_TECHNICIAN"], [notMine]);
        var manager = await env.Factory.LoginAsync("gestor@a.test", ApiFactory.MemberPassword);

        var stats = await manager.GetFromJsonAsync<JsonElement>(Overview, Ct);

        Assert.True(stats.GetProperty("scoped").GetBoolean());
        Assert.Equal(1, stats.GetProperty("companies").GetProperty("total").GetInt32());
        Assert.Equal(1, stats.GetProperty("workers").GetProperty("total").GetInt32());
        Assert.Equal("Minha", Assert.Single(stats.GetProperty("capacity").EnumerateArray()).GetProperty("name").GetString());

        // Só as memberships dentro do seu âmbito: ele próprio e o colega; nunca o ADMIN nem o utilizador da outra empresa.
        var members = stats.GetProperty("members");
        Assert.Equal(2, members.GetProperty("active").GetInt32());
        Assert.Equal(JsonValueKind.Null, stats.GetProperty("errors").ValueKind);
    }

    [Fact]
    public async Task Utilizador_ve_operacoes_sem_membros_nem_erros_e_anonimo_e_recusado()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        await TwoTenants.AddMemberAsync(env.AdminA, "user@a.test", ["OCCUPATIONAL_TECHNICIAN"]);
        var user = await env.Factory.LoginAsync("user@a.test", ApiFactory.MemberPassword);

        var stats = await user.GetFromJsonAsync<JsonElement>(Overview, Ct);
        var anonymous = await env.Factory.CreateClient().GetAsync(Overview, Ct);

        Assert.Equal(0, stats.GetProperty("companies").GetProperty("total").GetInt32());
        Assert.Equal(12, stats.GetProperty("admissions").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, stats.GetProperty("members").ValueKind);
        Assert.Equal(JsonValueKind.Null, stats.GetProperty("errors").ValueKind);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }

    private static async Task PostAsync(HttpClient client, string path) =>
        (await client.PostAsync(path, null, Ct)).EnsureSuccessStatusCode();
}
