using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Previta.IntegrationTests;

/// <summary>
/// Área de suporte: fluxo completo, filtros e paginação, visibilidade por papel, isolamento entre tenants,
/// acesso da plataforma auditado e RLS em SQL directo.
/// </summary>
[Collection(PostgresTestGroup.Name)]
public sealed class SupportTicketTests(PostgresFixture postgres)
{
    private const string Url = "/api/v1/support/tickets";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Colaborador_abre_ticket_admin_responde_e_nota_interna_fica_escondida()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        var employee = await AddUserAsync(env, env.AdminA, "ana@a.test", "EMPLOYEE");

        var opened = await employee.PostAsJsonAsync(Url, new { subject = "Não consigo marcar exame", message = "Dá erro ao gravar.", category = "Problem", area = "Scheduling", priority = "High" }, Ct);
        Assert.Equal(HttpStatusCode.Created, opened.StatusCode);
        var openedBody = await opened.Content.ReadFromJsonAsync<JsonElement>(Ct);
        var ticket = openedBody.GetProperty("ticket");
        var id = ticket.GetProperty("id").GetGuid();
        Assert.Equal("Open", ticket.GetProperty("status").GetString());
        Assert.Equal(env.TenantA, ticket.GetProperty("tenantId").GetGuid());
        Assert.True(ticket.GetProperty("number").GetInt64() >= 1000);
        Assert.Equal("ana@a.test", ticket.GetProperty("requesterName").GetString());
        Assert.Equal("Requester", openedBody.GetProperty("viewerRole").GetString());

        var reply = await env.AdminA.PostAsJsonAsync($"{Url}/{id}/messages", new { body = "Pode enviar um print?" }, Ct);
        var note = await env.AdminA.PostAsJsonAsync($"{Url}/{id}/messages", new { body = "Parece bug da agenda", @internal = true }, Ct);
        Assert.Equal(HttpStatusCode.Created, reply.StatusCode);
        Assert.Equal(HttpStatusCode.Created, note.StatusCode);

        var asEmployee = await employee.GetFromJsonAsync<JsonElement>($"{Url}/{id}", Ct);
        var asAdmin = await env.AdminA.GetFromJsonAsync<JsonElement>($"{Url}/{id}", Ct);

        Assert.Equal("WaitingOnRequester", asEmployee.GetProperty("ticket").GetProperty("status").GetString());
        Assert.Equal(2, asEmployee.GetProperty("messages").GetArrayLength());
        Assert.Equal(3, asAdmin.GetProperty("messages").GetArrayLength());
        Assert.Equal("Agent", asAdmin.GetProperty("viewerRole").GetString());
        Assert.Equal("Closed", Assert.Single(asEmployee.GetProperty("allowedStatuses").EnumerateArray()).GetString());

        // O requerente não atribui nem põe "em curso"; pode fechar.
        var assign = await employee.PutAsJsonAsync($"{Url}/{id}/assignee", new { assigneeUserId = Guid.CreateVersion7() }, Ct);
        Assert.Equal(HttpStatusCode.Forbidden, assign.StatusCode);
        var inProgress = await employee.PutAsJsonAsync($"{Url}/{id}/status", new { status = "InProgress" }, Ct);
        Assert.Equal("SUPPORT.TICKET.INVALID_TRANSITION", await AuthTests.CodeAsync(inProgress));
        var internalNote = await employee.PostAsJsonAsync($"{Url}/{id}/messages", new { body = "x", @internal = true }, Ct);
        Assert.Equal("SUPPORT.TICKET.INTERNAL_NOTE_FORBIDDEN", await AuthTests.CodeAsync(internalNote));

        var closed = await employee.PutAsJsonAsync($"{Url}/{id}/status", new { status = "Closed" }, Ct);
        Assert.Equal(HttpStatusCode.OK, closed.StatusCode);
        var afterClose = await env.AdminA.PostAsJsonAsync($"{Url}/{id}/messages", new { body = "Mais uma coisa" }, Ct);
        Assert.Equal("SUPPORT.TICKET.CLOSED", await AuthTests.CodeAsync(afterClose));
    }

    [Fact]
    public async Task Agente_atribui_a_si_e_filtra_lista_com_paginacao()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        var employee = await AddUserAsync(env, env.AdminA, "rui@a.test", "EMPLOYEE");
        var ids = new List<Guid>();
        for (var i = 1; i <= 5; i++)
        {
            ids.Add(await OpenAsync(employee, $"Pedido {i}", area: i % 2 == 0 ? "Documents" : "Account", priority: i == 5 ? "Urgent" : "Normal"));
        }

        var me = (await env.AdminA.GetFromJsonAsync<JsonElement>("/api/v1/auth/me", Ct)).GetProperty("id").GetGuid();
        var assigned = await env.AdminA.PutAsJsonAsync($"{Url}/{ids[0]}/assignee", new { assigneeUserId = me }, Ct);
        var assignedBody = await assigned.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal("InProgress", assignedBody.GetProperty("ticket").GetProperty("status").GetString());
        Assert.Equal("Admin Tenant A", assignedBody.GetProperty("ticket").GetProperty("assigneeName").GetString());

        var page1 = await env.AdminA.GetFromJsonAsync<JsonElement>($"{Url}?pageSize=2&sort=number", Ct);
        Assert.Equal(5, page1.GetProperty("totalCount").GetInt64());
        Assert.Equal(3, page1.GetProperty("totalPages").GetInt32());
        Assert.True(page1.GetProperty("hasNextPage").GetBoolean());
        Assert.Equal(ids[0], page1.GetProperty("items")[0].GetProperty("id").GetGuid());

        Assert.Equal(1, await CountAsync(env.AdminA, "assignedToMe=true"));
        Assert.Equal(4, await CountAsync(env.AdminA, "assigned=false"));
        Assert.Equal(2, await CountAsync(env.AdminA, "area=Documents"));
        Assert.Equal(5, await CountAsync(env.AdminA, "status=Open,InProgress"));
        Assert.Equal(1, await CountAsync(env.AdminA, "status=InProgress"));
        Assert.Equal(1, await CountAsync(env.AdminA, "q=Pedido%203"));
        var byPriority = await env.AdminA.GetFromJsonAsync<JsonElement>($"{Url}?sort=-priority", Ct);
        Assert.Equal("Urgent", byPriority.GetProperty("items")[0].GetProperty("priority").GetString());

        var number = page1.GetProperty("items")[1].GetProperty("number").GetInt64();
        Assert.Equal(1, await CountAsync(env.AdminA, $"q=%23{number}"));

        var counts = await env.AdminA.GetFromJsonAsync<JsonElement>($"{Url}/counts", Ct);
        Assert.Equal(5, counts.GetProperty("total").GetInt32());
        Assert.Equal(4, counts.GetProperty("byStatus").GetProperty("Open").GetInt32());

        var badFilter = await env.AdminA.GetAsync($"{Url}?status=Nope", Ct);
        Assert.Equal(HttpStatusCode.BadRequest, badFilter.StatusCode);
        Assert.Equal("FILTER.INVALID", await AuthTests.CodeAsync(badFilter));
        var badSort = await env.AdminA.GetAsync($"{Url}?sort=tenantId", Ct);
        Assert.Equal("PAGING.INVALID_SORT", await AuthTests.CodeAsync(badSort));
    }

    [Fact]
    public async Task Colaborador_so_ve_os_seus_e_outro_tenant_nao_ve_nada()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        var ana = await AddUserAsync(env, env.AdminA, "ana@a.test", "EMPLOYEE");
        var rui = await AddUserAsync(env, env.AdminA, "rui@a.test", "EMPLOYEE");
        var anaTicket = await OpenAsync(ana, "Da Ana");
        await OpenAsync(rui, "Do Rui");

        Assert.Equal(1, await CountAsync(ana, string.Empty));
        Assert.Equal(HttpStatusCode.NotFound, (await rui.GetAsync($"{Url}/{anaTicket}", Ct)).StatusCode);

        Assert.Equal(0, await CountAsync(env.AdminB, string.Empty));
        Assert.Equal(HttpStatusCode.NotFound, (await env.AdminB.GetAsync($"{Url}/{anaTicket}", Ct)).StatusCode);
        var replyB = await env.AdminB.PostAsJsonAsync($"{Url}/{anaTicket}/messages", new { body = "intruso" }, Ct);
        Assert.Equal(HttpStatusCode.NotFound, replyB.StatusCode);
        var tenantFilter = await env.AdminB.GetAsync($"{Url}?tenantId={env.TenantA}", Ct);
        Assert.Equal(HttpStatusCode.Forbidden, tenantFilter.StatusCode);

        // TenantId no corpo é ignorado: o ticket fica no tenant do contexto.
        var forged = await env.AdminB.PostAsJsonAsync(Url, new { subject = "x", message = "y", tenantId = env.TenantA }, Ct);
        var forgedBody = await forged.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(env.TenantB, forgedBody.GetProperty("ticket").GetProperty("tenantId").GetGuid());

        Assert.Equal(HttpStatusCode.Unauthorized, (await env.Factory.CreateClient().GetAsync(Url, Ct)).StatusCode);
    }

    [Fact]
    public async Task Ticket_da_area_clinica_so_aparece_a_agentes_com_permissao()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        var doctor = await AddUserAsync(env, env.AdminA, "medico@a.test", "OCCUPATIONAL_DOCTOR");
        var hr = await AddUserAsync(env, env.AdminA, "rh@a.test", "HR_MANAGER");
        var clinical = await OpenAsync(doctor, "Não consigo abrir a ficha", area: "Clinical");
        await OpenAsync(doctor, "Dúvida de agenda", area: "Scheduling");

        Assert.Equal(1, await CountAsync(hr, string.Empty));
        Assert.Equal(HttpStatusCode.NotFound, (await hr.GetAsync($"{Url}/{clinical}", Ct)).StatusCode);
        Assert.Equal(2, await CountAsync(env.AdminA, string.Empty));
        Assert.Equal(HttpStatusCode.OK, (await env.AdminA.GetAsync($"{Url}/{clinical}", Ct)).StatusCode);
        Assert.Equal(2, await CountAsync(doctor, string.Empty));
    }

    [Fact]
    public async Task Plataforma_ve_todos_os_tenants_responde_e_fica_auditado()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        var ticketA = await OpenAsync(env.AdminA, "Problema A");
        await OpenAsync(env.AdminB, "Problema B");

        Assert.Equal(2, await CountAsync(env.PlatformAdmin, string.Empty));
        Assert.Equal(1, await CountAsync(env.PlatformAdmin, $"tenantId={env.TenantB}"));

        var detail = await env.PlatformAdmin.GetFromJsonAsync<JsonElement>($"{Url}/{ticketA}", Ct);
        Assert.Equal("Agent", detail.GetProperty("viewerRole").GetString());
        var reply = await env.PlatformAdmin.PostAsJsonAsync($"{Url}/{ticketA}/messages", new { body = "Estamos a ver." }, Ct);
        Assert.Equal(HttpStatusCode.Created, reply.StatusCode);

        var asA = await env.AdminA.GetFromJsonAsync<JsonElement>($"{Url}/{ticketA}", Ct);
        Assert.Equal("WaitingOnRequester", asA.GetProperty("ticket").GetProperty("status").GetString());

        // Sem organização (o seeder de produção não a cria), o administrador de plataforma responde mas não abre tickets.
        var open = await env.PlatformAdmin.PostAsJsonAsync(Url, new { subject = "x", message = "y" }, Ct);
        Assert.Equal(HttpStatusCode.Forbidden, open.StatusCode);

        await using var db = env.Factory.CreateAdminDbContext();
        var audited = await db.Database
            .SqlQuery<string>($"SELECT action AS \"Value\" FROM audit.events WHERE resource_id = {ticketA} AND reason = 'acesso de suporte da plataforma'")
            .ToListAsync(Ct);
        Assert.Contains("support.ticket_read", audited);
        Assert.Contains("support.ticket_reply", audited);
    }

    [Fact]
    public async Task RLS_isola_tickets_em_SQL_directo()
    {
        var env = await TwoTenants.CreateAsync(postgres);
        await using var _ = env.Factory;
        await OpenAsync(env.AdminA, "Só do A");

        await using var connection = new NpgsqlConnection(env.Factory.Database.AppConnectionString);
        await connection.OpenAsync(Ct);

        Assert.Equal(0L, await ScalarAsync(connection, "SELECT count(*) FROM support.tickets"));
        Assert.Equal(0L, await ScalarAsync(connection, "SELECT count(*) FROM support.ticket_messages"));
        await ScalarAsync(connection, $"SELECT set_config('app.tenant_id', '{env.TenantB}', false)");
        Assert.Equal(0L, await ScalarAsync(connection, "SELECT count(*) FROM support.tickets"));
        await ScalarAsync(connection, $"SELECT set_config('app.tenant_id', '{env.TenantA}', false)");
        Assert.Equal(1L, await ScalarAsync(connection, "SELECT count(*) FROM support.tickets"));
        Assert.Equal(1L, await ScalarAsync(connection, "SELECT count(*) FROM support.ticket_messages"));

        // A aplicação não apaga tickets.
        var delete = await Assert.ThrowsAsync<PostgresException>(() => ScalarAsync(connection, "DELETE FROM support.tickets"));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, delete.SqlState);
    }

    private static async Task<HttpClient> AddUserAsync(TwoTenants env, HttpClient admin, string email, string role)
    {
        await TwoTenants.AddMemberAsync(admin, email, [role]);
        return await env.Factory.LoginAsync(email, ApiFactory.MemberPassword);
    }

    private static async Task<Guid> OpenAsync(HttpClient client, string subject, string area = "General", string priority = "Normal")
    {
        var response = await client.PostAsJsonAsync(Url, new { subject, message = "Detalhe do pedido", area, priority }, Ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("ticket").GetProperty("id").GetGuid();
    }

    private static async Task<long> CountAsync(HttpClient client, string query)
    {
        var response = await client.GetAsync($"{Url}?{query}", Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("totalCount").GetInt64();
    }

    private static async Task<object?> ScalarAsync(NpgsqlConnection connection, string sql)
    {
#pragma warning disable CA2100 // SQL de teste com valores gerados internamente.
        await using var command = new NpgsqlCommand(sql, connection);
#pragma warning restore CA2100
        return await command.ExecuteScalarAsync(Ct);
    }
}
