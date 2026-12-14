using Previta.Domain.Identity;

namespace Previta.UnitTests.Domain;

public sealed class IdentityTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Utilizador_bloqueia_ao_atingir_o_limite_e_desbloqueia_depois()
    {
        var user = User.Create(Guid.CreateVersion7(), "Ana@Previta.AO", "Ana", "hash").Value;
        Assert.Equal("ana@previta.ao", user.Email.Value);

        for (var i = 0; i < 5; i++)
        {
            user.RecordFailedLogin(Now, 5, TimeSpan.FromMinutes(15));
        }

        Assert.False(user.CanSignIn(Now.AddMinutes(14)));
        Assert.True(user.CanSignIn(Now.AddMinutes(15)));

        user.RecordSuccessfulLogin(Now.AddMinutes(16));
        Assert.Equal(0, user.FailedLoginCount);
    }

    [Theory]
    [InlineData("sem-arroba")]
    [InlineData("a@")]
    [InlineData("")]
    public void Email_invalido_e_rejeitado(string email)
    {
        Assert.Equal(IdentityErrors.EmailInvalid, User.Create(Guid.CreateVersion7(), email, "X", "hash").Error);
    }

    [Fact]
    public void Membership_normaliza_o_papel_e_rejeita_papeis_que_ja_nao_existem()
    {
        var ok = Membership.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), [" nurse", "NURSE"], null);
        Assert.Equal(["NURSE"], ok.Value.Roles);

        Assert.Equal(IdentityErrors.UnknownRole, Membership.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), ["PLATFORM_SUPER_ADMIN"], null).Error);
        Assert.Equal(IdentityErrors.UnknownRole, Membership.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), ["ADMIN"], null).Error);
        Assert.Equal(IdentityErrors.RolesRequired, Membership.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), [], null).Error);
    }

    [Fact]
    public void Refresh_token_nunca_ultrapassa_o_fim_da_sessao()
    {
        var session = Session.Start(Guid.CreateVersion7(), Guid.CreateVersion7(), Now, TimeSpan.FromHours(1), "ua");
        var token = session.IssueRefreshToken(Guid.CreateVersion7(), new byte[32], Now, TimeSpan.FromDays(1));

        Assert.Equal(session.ExpiresAt, token.ExpiresAt);
        Assert.True(session.IsActive(Now));
        session.Revoke(SessionRevocationReason.Logout, Now);
        Assert.False(session.IsActive(Now));
    }

    [Fact]
    public void Catalogo_tem_papeis_de_gestao_e_clinicos()
    {
        string[] expected =
        [
            "PLATFORM_SUPER_ADMIN", "PLATFORM_SUPPORT", "TENANT_ADMIN", "COMPANY_ADMIN", "HR_MANAGER", "OCCUPATIONAL_DOCTOR",
            "NURSE", "OCCUPATIONAL_TECHNICIAN", "RECEPTIONIST", "LABORATORY_TECHNICIAN", "EMPLOYEE", "AUDITOR",
        ];
        Assert.All(expected, r => Assert.True(Roles.Platform.ContainsKey(r) || Roles.Tenant.ContainsKey(r), r));

        // PLATFORM_SUPPORT só tem permissões sobre tickets de suporte, nunca sobre dados dos tenants.
        Assert.All(Roles.Platform[Roles.PlatformSupport], p => Assert.StartsWith("support.tickets.", p, StringComparison.Ordinal));

        // Toda a permissão existente é dada a algum papel (de plataforma ou de tenant).
        var granted = Roles.Tenant.Values.Concat(Roles.Platform.Values).SelectMany(p => p).ToHashSet(StringComparer.Ordinal);
        Assert.Equal(Permissions.All.Order(StringComparer.Ordinal), granted.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Dados_de_saude_so_para_a_equipa_clinica_e_aptidao_so_para_o_medico()
    {
        // ADR-025: o TENANT_ADMIN gere a organização mas não vê resultados nem notas clínicas.
        var withRecords = Roles.Tenant.Where(r => r.Value.Contains(Permissions.ClinicalRecordsRead)).Select(r => r.Key).Order(StringComparer.Ordinal);
        var withAptitude = Roles.Tenant.Where(r => r.Value.Contains(Permissions.ClinicalAptitudeIssue)).Select(r => r.Key);

        Assert.Equal(["LABORATORY_TECHNICIAN", "NURSE", "OCCUPATIONAL_DOCTOR"], withRecords);
        Assert.Equal(["OCCUPATIONAL_DOCTOR"], withAptitude);
        Assert.Equal(Roles.Clinical.Order(StringComparer.Ordinal), withRecords);
    }
}
