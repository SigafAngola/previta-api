using Previta.Application.Abstractions.Auditing;
using Previta.Application.Common;
using Previta.Application.Organization.Profile.RenameOrganization;
using Previta.Application.Security;
using Previta.Domain.Platform.Tenants;

namespace Previta.UnitTests.Application;

/// <summary>Caso de uso RenameOrganization pelo mediador: autorização, validação e regras, pela ordem do pipeline.</summary>
public sealed class OrganizationPipelineTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static (ApplicationHarness App, Tenant Tenant) WithTenant(Func<ApplicationHarness, Guid, ApplicationHarness> role)
    {
        var tenant = Tenant.Create(Guid.CreateVersion7(), "Clínica Luanda", "clinica-luanda").Value;
        var app = role(new ApplicationHarness(), tenant.Id);
        app.Tenants.Add(tenant);
        return (app, tenant);
    }

    [Fact]
    public async Task Admin_muda_o_nome_da_propria_organizacao_grava_e_audita()
    {
        var (app, tenant) = WithTenant((h, id) => h.AsAdmin(id));
        await using var _ = app;

        var result = await app.Sender.SendAsync(new RenameOrganizationCommand("Clínica Benguela", null), Ct);

        Assert.True(result.IsSuccess);
        Assert.Equal("Clínica Benguela", tenant.Name);
        Assert.Equal(1, app.UnitOfWork.Saves);
        var audit = Assert.Single(app.Audit.Entries);
        Assert.Equal((RenameOrganizationCommand.AuditAction, AuditOutcomes.Success), (audit.Action, audit.Outcome));
    }

    [Fact]
    public async Task Utilizador_sem_permissao_e_recusado_e_a_recusa_fica_auditada()
    {
        var (app, _) = WithTenant((h, id) => h.AsUser(id));
        await using var _app = app;

        var result = await app.Sender.SendAsync(new RenameOrganizationCommand("X", null), Ct);

        Assert.Equal(AccessErrors.Forbidden, result.Error);
        Assert.Equal(0, app.UnitOfWork.Saves);
        var audit = Assert.Single(app.Audit.Entries);
        Assert.Equal((RenameOrganizationCommand.AuditAction, AuditOutcomes.Denied), (audit.Action, audit.Outcome));
    }

    [Fact]
    public async Task Gestor_tambem_nao_muda_a_organizacao()
    {
        var (app, _) = WithTenant((h, id) => h.AsManager(id, Guid.CreateVersion7()));
        await using var _app = app;

        var result = await app.Sender.SendAsync(new RenameOrganizationCommand("X", null), Ct);

        Assert.Equal(AccessErrors.Forbidden, result.Error);
    }

    [Fact]
    public async Task Sem_autenticacao_devolve_401()
    {
        await using var app = new ApplicationHarness();

        var result = await app.Sender.SendAsync(new RenameOrganizationCommand("X", null), Ct);

        Assert.Equal(AccessErrors.Unauthenticated, result.Error);
    }

    [Fact]
    public async Task Autorizacao_corre_antes_da_validacao()
    {
        // Quem não tem acesso não recebe detalhes de validação.
        var (app, _) = WithTenant((h, id) => h.AsUser(id));
        await using var _app = app;

        var result = await app.Sender.SendAsync(new RenameOrganizationCommand("", null), Ct);

        Assert.Equal(AccessErrors.Forbidden, result.Error);
        Assert.Null(result.FieldErrors);
    }

    [Fact]
    public async Task Pedido_invalido_devolve_erros_por_campo_sem_gravar()
    {
        var (app, _) = WithTenant((h, id) => h.AsAdmin(id));
        await using var _app = app;

        var result = await app.Sender.SendAsync(new RenameOrganizationCommand("", null), Ct);

        Assert.Equal(ValidationExtensions.ValidationErrorCode, result.Error!.Code);
        Assert.Contains("Name", result.FieldErrors!.Keys);
        Assert.Equal(0, app.UnitOfWork.Saves);
    }

    [Fact]
    public async Task Versao_diferente_do_if_match_devolve_412()
    {
        var (app, tenant) = WithTenant((h, id) => h.AsAdmin(id));
        await using var _app = app;

        var result = await app.Sender.SendAsync(new RenameOrganizationCommand("Outro nome", tenant.Version + 5), Ct);

        Assert.Equal(ConcurrencyErrors.VersionMismatch, result.Error);
        Assert.Equal(0, app.UnitOfWork.Saves);
    }
}
