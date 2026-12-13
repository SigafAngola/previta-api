using Previta.Domain.Identity;

namespace Previta.UnitTests.Domain;

public sealed class PasswordResetChallengeTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 13, 10, 0, 0, TimeSpan.Zero);
    private static readonly byte[] TokenHash = new byte[32];

    private static PasswordResetChallenge NewChallenge() =>
        PasswordResetChallenge.Issue(Guid.CreateVersion7(), Guid.CreateVersion7(), [1, 2, 3], Now, TimeSpan.FromMinutes(10));

    [Fact]
    public void Codigo_certo_dentro_do_prazo_gera_token_que_so_se_consome_uma_vez()
    {
        var challenge = NewChallenge();

        Assert.True(challenge.VerifyCode(true, Now.AddMinutes(5), 5, TokenHash, TimeSpan.FromMinutes(15)).IsSuccess);
        Assert.Equal(Now.AddMinutes(20), challenge.ResetTokenExpiresAt);
        Assert.False(challenge.AcceptsCode(Now.AddMinutes(5), 5));

        Assert.True(challenge.Consume(Now.AddMinutes(6)).IsSuccess);
        Assert.Equal(IdentityErrors.InvalidResetToken, challenge.Consume(Now.AddMinutes(7)).Error);
    }

    [Fact]
    public void Codigo_expirado_e_recusado_mesmo_se_certo()
    {
        var challenge = NewChallenge();

        var result = challenge.VerifyCode(true, Now.AddMinutes(10), 5, TokenHash, TimeSpan.FromMinutes(15));

        Assert.Equal(IdentityErrors.InvalidResetCode, result.Error);
        Assert.Null(challenge.ResetTokenHash);
    }

    [Fact]
    public void Ao_esgotar_as_tentativas_nem_o_codigo_certo_e_aceite()
    {
        var challenge = NewChallenge();
        for (var i = 0; i < 5; i++)
        {
            Assert.True(challenge.VerifyCode(false, Now, 5, TokenHash, TimeSpan.FromMinutes(15)).IsFailure);
        }

        Assert.Equal(5, challenge.FailedAttempts);
        Assert.True(challenge.VerifyCode(true, Now, 5, TokenHash, TimeSpan.FromMinutes(15)).IsFailure);
    }

    [Fact]
    public void Pedido_anulado_nao_aceita_codigo_nem_token()
    {
        var challenge = NewChallenge();
        challenge.VerifyCode(true, Now, 5, TokenHash, TimeSpan.FromMinutes(15));

        challenge.Invalidate(Now.AddMinutes(1));

        Assert.False(challenge.AcceptsResetToken(Now.AddMinutes(1)));
        Assert.True(challenge.Consume(Now.AddMinutes(1)).IsFailure);
    }

    [Fact]
    public void Token_expirado_nao_pode_ser_consumido()
    {
        var challenge = NewChallenge();
        challenge.VerifyCode(true, Now, 5, TokenHash, TimeSpan.FromMinutes(15));

        Assert.True(challenge.Consume(Now.AddMinutes(15)).IsFailure);
    }

    [Fact]
    public void Recuperar_password_desbloqueia_a_conta()
    {
        var user = User.Create(Guid.CreateVersion7(), "ana@previta.ao", "Ana", "hash-antigo").Value;
        for (var i = 0; i < 5; i++)
        {
            user.RecordFailedLogin(Now, 5, TimeSpan.FromMinutes(15));
        }

        user.ResetPassword("hash-novo");

        Assert.True(user.CanSignIn(Now));
        Assert.Equal("hash-novo", user.PasswordHash);
        Assert.Equal(0, user.FailedLoginCount);
    }
}
