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
    public void Membership_normaliza_papeis_e_rejeita_papeis_de_plataforma()
    {
        var ok = Membership.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), ["hr_manager", "HR_MANAGER", "nurse"], null);
        Assert.Equal(["HR_MANAGER", "NURSE"], ok.Value.Roles);

        Assert.Equal(IdentityErrors.UnknownRole, Membership.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), [Roles.PlatformSuperAdmin], null).Error);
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
    public void Papeis_do_documento_mestre_existem_no_catalogo()
    {
        string[] expected =
        [
            "PLATFORM_SUPER_ADMIN", "PLATFORM_SUPPORT", "TENANT_ADMIN", "COMPANY_ADMIN", "HR_MANAGER", "OCCUPATIONAL_DOCTOR",
            "NURSE", "OCCUPATIONAL_TECHNICIAN", "RECEPTIONIST", "LABORATORY_TECHNICIAN", "EMPLOYEE", "AUDITOR",
        ];
        Assert.All(expected, r => Assert.True(Roles.Platform.ContainsKey(r) || Roles.Tenant.ContainsKey(r), r));

        // PLATFORM_SUPPORT só tem permissões sobre tickets de suporte, nunca sobre dados dos tenants.
        Assert.All(Roles.Platform[Roles.PlatformSupport], p => Assert.StartsWith("support.tickets.", p, StringComparison.Ordinal));
    }
}
